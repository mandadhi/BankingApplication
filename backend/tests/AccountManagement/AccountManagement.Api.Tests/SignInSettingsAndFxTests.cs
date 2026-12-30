using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Banking.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace AccountManagement.Api.Tests;

/// <summary>Own database: these tests change bank-wide settings.</summary>
public sealed class SettingsDatabaseApiFactory : BankingApiFactory, IAsyncLifetime
{
    private readonly SqlServerTestDatabase _database = new();

    public string? SkipReason => _database.UnavailableReason;

    protected override string ConnectionString => _database.ConnectionString ?? UnreachableDatabase;

    public async ValueTask InitializeAsync()
    {
        await _database.InitializeAsync();
        if (_database.IsAvailable)
        {
            await Services.GetRequiredService<Banking.Platform.Persistence.DatabaseMigrator>().MigrateAsync(TestContext.Current.CancellationToken);
        }
    }

    public new async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}

public sealed class SignInSettingsAndFxTests(SettingsDatabaseApiFactory factory) : IClassFixture<SettingsDatabaseApiFactory>
{
    private HttpClient Anonymous()
    {
        Assert.SkipWhen(factory.SkipReason is not null, factory.SkipReason ?? string.Empty);
        return factory.CreateClient();
    }

    private HttpClient As(string subject, string role)
    {
        var client = Anonymous();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwt.Create(subject, role));
        return client;
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken))!;

    [Fact]
    public async Task SignUp_IssuesWorkingCustomerSession_AndRejectsDuplicatesAndWeakPasswords()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = Anonymous();

        var weak = await client.PostAsJsonAsync("/api/v1/auth/signup", new { firstName = "Ada", lastName = "Byron", email = "ada@example.test", password = "short1" }, ct);
        weak.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Json(weak)).GetProperty("errors").TryGetProperty("password", out _).ShouldBeTrue();

        var signup = await client.PostAsJsonAsync("/api/v1/auth/signup", new { firstName = "Ada", lastName = "Byron", email = "Ada@Example.test", password = "Analytical-Engine-1843" }, ct);
        signup.StatusCode.ShouldBe(HttpStatusCode.Created);
        var token = (await Json(signup)).GetProperty("accessToken").GetString();

        var me = Anonymous();
        me.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var profile = await Json(await me.GetAsync("/api/v1/me", ct));
        profile.GetProperty("roles")[0].GetString().ShouldBe("Customer");
        profile.GetProperty("scope").GetProperty("customerId").ValueKind.ShouldBe(JsonValueKind.String);

        var duplicate = await client.PostAsJsonAsync("/api/v1/auth/signup", new { firstName = "Ada", lastName = "B", email = "ada@example.test", password = "Analytical-Engine-1843" }, ct);
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await client.PostAsJsonAsync("/api/v1/auth/signin", new { email = "ADA@example.test", password = "Analytical-Engine-1843" }, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SignIn_LocksAfterRepeatedWrongPasswords_WithTheSameMessageForUnknownEmails()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = Anonymous();
        (await client.PostAsJsonAsync("/api/v1/auth/signup", new { firstName = "Lock", lastName = "Test", email = "lock@example.test", password = "Correct-Horse-42" }, ct)).EnsureSuccessStatusCode();

        var unknown = await client.PostAsJsonAsync("/api/v1/auth/signin", new { email = "nobody@example.test", password = "Whatever-123" }, ct);
        unknown.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var wrong = await client.PostAsJsonAsync("/api/v1/auth/signin", new { email = "lock@example.test", password = "Wrong-Password-1" }, ct);
        wrong.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Json(wrong)).GetProperty("detail").GetString().ShouldBe((await Json(unknown)).GetProperty("detail").GetString());

        for (var i = 0; i < 4; i++)
        {
            await client.PostAsJsonAsync("/api/v1/auth/signin", new { email = "lock@example.test", password = "Wrong-Password-1" }, ct);
        }

        var locked = await client.PostAsJsonAsync("/api/v1/auth/signin", new { email = "lock@example.test", password = "Correct-Horse-42" }, ct);
        locked.StatusCode.ShouldBe((HttpStatusCode)423);
        (await Json(locked)).GetProperty("code").GetString().ShouldBe("auth.locked_out");
    }

    [Fact]
    public async Task Settings_AreReadableByAuditor_ChangeableOnlyByAdmin_AndTakeEffectImmediately()
    {
        var ct = TestContext.Current.CancellationToken;
        (await As("c1", "Customer").GetAsync("/api/v1/settings", ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var groups = await Json(await As("auditor", "Auditor").GetAsync("/api/v1/settings", ct));
        groups.EnumerateArray().Select(g => g.GetProperty("category").GetString()).ShouldContain("Sign-in");
        (await As("auditor", "Auditor").PutAsJsonAsync("/api/v1/settings/fx.enabled", new { value = "false" }, ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var admin = As("admin", "BankAdmin");
        (await admin.PutAsJsonAsync("/api/v1/settings/signin.maxFailedAttempts", new { value = "99" }, ct)).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await admin.PutAsJsonAsync("/api/v1/settings/no.such.key", new { value = "1" }, ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var off = await admin.PutAsJsonAsync("/api/v1/settings/signin.selfSignup.enabled", new { value = "false" }, ct);
        off.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Json(off)).GetProperty("updatedBy").GetString().ShouldBe("admin");
        var closed = await Anonymous().PostAsJsonAsync("/api/v1/auth/signup", new { firstName = "Late", lastName = "Comer", email = "late@example.test", password = "Late-Comer-2026" }, ct);
        closed.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Json(closed)).GetProperty("code").GetString().ShouldBe("auth.signup_closed");
        (await Json(await Anonymous().GetAsync("/api/v1/auth/options", ct))).GetProperty("selfSignupEnabled").GetBoolean().ShouldBeFalse();

        (await admin.PutAsJsonAsync("/api/v1/settings/signin.selfSignup.enabled", new { value = "true" }, ct)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task FxQuote_UsesAdminRatesAndMargin_AndRespectsTheSwitch()
    {
        var ct = TestContext.Current.CancellationToken;
        var customer = As("c1", "Customer");
        var admin = As("admin", "BankAdmin");
        (await admin.PutAsJsonAsync("/api/v1/settings/fx.spreadPercent", new { value = "0.5" }, ct)).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync("/api/v1/fx/rates/EUR", new { unitsPerBase = 0.92m }, ct)).EnsureSuccessStatusCode();
        (await customer.PutAsJsonAsync("/api/v1/fx/rates/EUR", new { unitsPerBase = 0.5m }, ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var quote = await Json(await customer.GetAsync("/api/v1/fx/quote?from=EUR&to=USD&amount=100", ct));
        quote.GetProperty("midRate").GetDecimal().ShouldBe(1.08695652m);
        quote.GetProperty("rate").GetDecimal().ShouldBe(1.08152174m);
        quote.GetProperty("convertedAmount").GetDecimal().ShouldBe(108.15m);

        var same = await Json(await customer.GetAsync("/api/v1/fx/quote?from=USD&to=USD&amount=100", ct));
        same.GetProperty("convertedAmount").GetDecimal().ShouldBe(100m);

        (await admin.PutAsJsonAsync("/api/v1/settings/fx.enabled", new { value = "false" }, ct)).EnsureSuccessStatusCode();
        var disabled = await customer.GetAsync("/api/v1/fx/quote?from=EUR&to=USD&amount=100", ct);
        disabled.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await Json(disabled)).GetProperty("code").GetString().ShouldBe("fx.disabled");
        (await admin.PutAsJsonAsync("/api/v1/settings/fx.enabled", new { value = "true" }, ct)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task PartnerBanks_AdminManagesThem_CustomersSeeOnlyEnabledOnes()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = As("admin", "BankAdmin");
        (await admin.PutAsJsonAsync("/api/v1/transfers/banks/ABC", new { name = "Alpha Bank", isEnabled = true }, ct)).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync("/api/v1/transfers/banks/XYZ", new { name = "Omega Bank", isEnabled = false }, ct)).EnsureSuccessStatusCode();

        var visible = await Json(await As("c1", "Customer").GetAsync("/api/v1/transfers/banks", ct));
        visible.EnumerateArray().Select(b => b.GetProperty("code").GetString()).ShouldBe(["ABC"]);
        (await Json(await admin.GetAsync("/api/v1/transfers/banks/manage", ct))).GetArrayLength().ShouldBe(2);
        (await As("c1", "Customer").GetAsync("/api/v1/transfers/banks/manage", ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
