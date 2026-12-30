using System.Globalization;

namespace Banking.BuildingBlocks.Application.Settings;

/// <summary>Value types a bank setting can hold. Persisted as invariant-culture text.</summary>
public enum SettingType
{
    Boolean = 1,
    Integer = 2,
    Decimal = 3,
}

/// <summary>
/// A runtime switch or limit the bank administrator controls. Modules declare their settings through
/// <see cref="ISettingDefinitionProvider"/>; the platform stores overrides, validates changes against
/// <see cref="Min"/>/<see cref="Max"/> and serves current values through <see cref="IBankSettings"/>.
/// </summary>
public sealed record SettingDefinition(
    string Key,
    string Category,
    string Label,
    string Description,
    SettingType Type,
    string DefaultValue,
    decimal? Min,
    decimal? Max,
    string? Unit,
    int Order)
{
    public static SettingDefinition Boolean(string key, string category, string label, string description, bool defaultValue, int order = 0) =>
        new(key, category, label, description, SettingType.Boolean, defaultValue ? "true" : "false", null, null, null, order);

    public static SettingDefinition Integer(string key, string category, string label, string description, int defaultValue, int min, int max, string? unit = null, int order = 0) =>
        new(key, category, label, description, SettingType.Integer, defaultValue.ToString(CultureInfo.InvariantCulture), min, max, unit, order);

    public static SettingDefinition Decimal(string key, string category, string label, string description, decimal defaultValue, decimal min, decimal max, string? unit = null, int order = 0) =>
        new(key, category, label, description, SettingType.Decimal, defaultValue.ToString(CultureInfo.InvariantCulture), min, max, unit, order);

    /// <summary>Parses and range-checks <paramref name="raw"/>; returns the normalized text or null when invalid.</summary>
    public string? Normalize(string? raw)
    {
        var text = raw?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        switch (Type)
        {
            case SettingType.Boolean:
                return bool.TryParse(text, out var flag) ? (flag ? "true" : "false") : null;
            case SettingType.Integer:
                return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var whole) && InRange(whole)
                    ? whole.ToString(CultureInfo.InvariantCulture)
                    : null;
            case SettingType.Decimal:
                return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number) && InRange(number) && decimal.Round(number, 4) == number
                    ? number.ToString(CultureInfo.InvariantCulture)
                    : null;
            default:
                return null;
        }
    }

    private bool InRange(decimal value) => (Min is null || value >= Min) && (Max is null || value <= Max);
}

/// <summary>Declares a module's settings. Registered as a singleton per module.</summary>
public interface ISettingDefinitionProvider
{
    IEnumerable<SettingDefinition> GetDefinitions();
}

/// <summary>
/// Current values of bank settings: the administrator's value when set, otherwise the definition's default.
/// Reads are cached briefly; a change made through the platform applies to the next request.
/// </summary>
public interface IBankSettings
{
    Task<bool> GetBooleanAsync(string key, CancellationToken cancellationToken);

    Task<int> GetIntegerAsync(string key, CancellationToken cancellationToken);

    Task<decimal> GetDecimalAsync(string key, CancellationToken cancellationToken);
}

/// <summary>Permissions for the settings screens.</summary>
public static class SettingsPermissions
{
    public const string Read = "settings.read";
    public const string Manage = "settings.manage";
}
