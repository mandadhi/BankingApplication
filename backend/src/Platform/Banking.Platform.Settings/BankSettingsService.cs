using System.Globalization;
using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Application.Settings;
using Banking.BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Banking.Platform.Settings;

/// <summary>Every setting declared by the enabled modules. Built once; duplicate keys fail start-up.</summary>
public sealed class SettingsCatalog
{
    public SettingsCatalog(IEnumerable<ISettingDefinitionProvider> providers)
    {
        var definitions = new Dictionary<string, SettingDefinition>(StringComparer.Ordinal);
        foreach (var definition in providers.SelectMany(p => p.GetDefinitions()))
        {
            if (definition.Normalize(definition.DefaultValue) is null)
            {
                throw new InvalidOperationException($"Setting '{definition.Key}' has an invalid default '{definition.DefaultValue}'.");
            }

            if (!definitions.TryAdd(definition.Key, definition))
            {
                throw new InvalidOperationException($"Setting '{definition.Key}' is declared twice.");
            }
        }

        Definitions = definitions;
    }

    public IReadOnlyDictionary<string, SettingDefinition> Definitions { get; }

    public SettingDefinition Get(string key) =>
        Definitions.TryGetValue(key, out var definition)
            ? definition
            : throw new InvalidOperationException($"Setting '{key}' is not declared by any enabled module.");
}

/// <summary>
/// Singleton reader. Values are cached for <see cref="CacheLifetime"/> and the cache is dropped on every change made
/// through this instance, so changes apply immediately here and within seconds on other instances.
/// </summary>
public sealed class BankSettingsStore(SettingsCatalog catalog, IServiceScopeFactory scopes, TimeProvider time) : IBankSettings
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(15);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile Snapshot? _snapshot;

    public async Task<bool> GetBooleanAsync(string key, CancellationToken cancellationToken) =>
        bool.Parse(await GetAsync(key, SettingType.Boolean, cancellationToken));

    public async Task<int> GetIntegerAsync(string key, CancellationToken cancellationToken) =>
        int.Parse(await GetAsync(key, SettingType.Integer, cancellationToken), CultureInfo.InvariantCulture);

    public async Task<decimal> GetDecimalAsync(string key, CancellationToken cancellationToken) =>
        decimal.Parse(await GetAsync(key, SettingType.Decimal, cancellationToken), CultureInfo.InvariantCulture);

    public void Invalidate() => _snapshot = null;

    internal async Task<IReadOnlyDictionary<string, BankSettingValue>> GetStoredAsync(CancellationToken cancellationToken)
    {
        var snapshot = _snapshot;
        if (snapshot is not null && snapshot.ExpiresAt > time.GetUtcNow())
        {
            return snapshot.Values;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            snapshot = _snapshot;
            if (snapshot is not null && snapshot.ExpiresAt > time.GetUtcNow())
            {
                return snapshot.Values;
            }

            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<SettingsDbContext>();
            var values = await db.Values.AsNoTracking().ToDictionaryAsync(v => v.Key, StringComparer.Ordinal, cancellationToken);
            _snapshot = new Snapshot(values, time.GetUtcNow() + CacheLifetime);
            return values;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<string> GetAsync(string key, SettingType type, CancellationToken cancellationToken)
    {
        var definition = catalog.Get(key);
        if (definition.Type != type)
        {
            throw new InvalidOperationException($"Setting '{key}' is a {definition.Type}, not a {type}.");
        }

        var stored = await GetStoredAsync(cancellationToken);

        // A stored value that no longer fits the definition (for example after a range change) falls back to the default.
        return stored.TryGetValue(key, out var value) && definition.Normalize(value.Value) is { } valid ? valid : definition.DefaultValue;
    }

    private sealed record Snapshot(IReadOnlyDictionary<string, BankSettingValue> Values, DateTimeOffset ExpiresAt);
}

public sealed record SettingDto(
    string Key,
    string Label,
    string Description,
    string Type,
    string Value,
    string DefaultValue,
    decimal? Min,
    decimal? Max,
    string? Unit,
    string? UpdatedBy,
    DateTimeOffset? UpdatedAtUtc);

public sealed record SettingGroupDto(string Category, IReadOnlyList<SettingDto> Settings);

/// <summary>Lists and changes settings for the administrator screens. Changes are audited.</summary>
public sealed class BankSettingsAdministration(
    SettingsCatalog catalog,
    BankSettingsStore store,
    SettingsDbContext db,
    ICurrentUser currentUser,
    IAuditTrail audit,
    ICorrelationContext correlation,
    TimeProvider time)
{
    private static readonly string[] CategoryOrder = ["Transfers", "Foreign exchange", "Accounts", "Sign-in", "Operations"];

    public async Task<IReadOnlyList<SettingGroupDto>> ListAsync(CancellationToken cancellationToken)
    {
        var stored = await store.GetStoredAsync(cancellationToken);
        return catalog.Definitions.Values
            .GroupBy(d => d.Category, StringComparer.Ordinal)
            .OrderBy(g => Array.IndexOf(CategoryOrder, g.Key) is var i && i < 0 ? int.MaxValue : i)
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new SettingGroupDto(g.Key, g.OrderBy(d => d.Order).ThenBy(d => d.Key, StringComparer.Ordinal).Select(d => ToDto(d, stored.GetValueOrDefault(d.Key))).ToList()))
            .ToList();
    }

    public async Task<SettingDto> UpdateAsync(string key, string? value, CancellationToken cancellationToken)
    {
        if (!catalog.Definitions.TryGetValue(key, out var definition))
        {
            throw new NotFoundException("Setting", key);
        }

        var normalized = definition.Normalize(value) ?? throw new DomainException("settings.invalid_value", Describe(definition));
        var actor = currentUser.SubjectId!;
        var now = time.GetUtcNow();
        var row = await db.Values.SingleOrDefaultAsync(v => v.Key == key, cancellationToken);
        if (row is null)
        {
            row = new BankSettingValue(key, normalized, actor, now);
            db.Values.Add(row);
        }
        else
        {
            row.Set(normalized, actor, now);
        }

        await db.SaveChangesAsync(cancellationToken);
        store.Invalidate();
        await audit.RecordAsync(new AuditRecord($"UpdateSetting:{key}={normalized}", "Settings", AuditOutcome.Succeeded, actor, key, correlation.CorrelationId, now, null), cancellationToken);
        return ToDto(definition, row);
    }

    private static SettingDto ToDto(SettingDefinition d, BankSettingValue? stored)
    {
        var current = stored is not null && d.Normalize(stored.Value) is { } valid ? valid : d.DefaultValue;
        return new SettingDto(d.Key, d.Label, d.Description, d.Type.ToString(), current, d.DefaultValue, d.Min, d.Max, d.Unit, stored?.UpdatedBy, stored?.UpdatedAtUtc);
    }

    private static string Describe(SettingDefinition d) => d.Type switch
    {
        SettingType.Boolean => "Enter true or false.",
        SettingType.Integer => $"Enter a whole number from {d.Min:0} to {d.Max:0}.",
        _ => $"Enter a number from {d.Min:0.####} to {d.Max:0.####} with at most four decimals.",
    };
}

internal sealed class SettingsPermissionProvider : IModulePermissionProvider
{
    public IEnumerable<PermissionGrant> GetGrants()
    {
        yield return new(PlatformRoles.BankAdmin, SettingsPermissions.Read);
        yield return new(PlatformRoles.BankAdmin, SettingsPermissions.Manage);
        yield return new(PlatformRoles.Auditor, SettingsPermissions.Read);
    }
}

public static class SettingsRegistration
{
    public static IServiceCollection AddPlatformSettings(this IServiceCollection services, Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
        Banking.Platform.Persistence.PersistenceRegistration.AddModuleDbContext<SettingsDbContext>(services, configuration, SettingsDbContext.Schema);
        services.AddSingleton<SettingsCatalog>();
        services.AddSingleton<BankSettingsStore>();
        services.AddSingleton<IBankSettings>(sp => sp.GetRequiredService<BankSettingsStore>());
        services.AddScoped<BankSettingsAdministration>();
        services.AddSingleton<IModulePermissionProvider, SettingsPermissionProvider>();
        return services;
    }
}
