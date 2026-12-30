using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Banking.BuildingBlocks.Application.Auditing;
using Banking.Testing;
using Shouldly;

namespace AccountManagement.Api.Tests;

/// <summary>HTTP-level behaviour that needs no database: authentication, authorization, validation, headers, contract.</summary>
public sealed class ApiSecurityTests(BankingApiFactory factory) : IClassFixture<BankingApiFactory>
{
    private HttpClient Client(string? token = null)
    {
        var client = factory.CreateClient();
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client;
    }

    private static object ValidCreateBody(string branch = "BR001") =>
        new { customerId = TestData.KnownCustomer, accountTypeCode = "SAVINGS", currency = "USD", branchCode = branch };

    [Fact]
    public async Task Liveness_IsAnonymousAndHardened()
    {
        var response = await Client().GetAsync("/health/live", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.GetValues("X-Content-Type-Options").ShouldContain("nosniff");
        response.Headers.GetValues("X-Frame-Options").ShouldContain("DENY");
        response.Headers.Contains("X-Correlation-ID").ShouldBeTrue();
        response.Headers.Contains("Server").ShouldBeFalse();
    }

    [Fact]
    public async Task CorrelationId_WellFormedInboundValue_IsEchoed()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        request.Headers.Add("X-Correlation-ID", "test-correlation-0001");

        var response = await Client().SendAsync(request, TestContext.Current.CancellationToken);

        response.Headers.GetValues("X-Correlation-ID").ShouldBe(["test-correlation-0001"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-jwt")]
    public async Task Accounts_WithoutValidToken_Returns401(string? token)
    {
        var response = await Client(token).GetAsync("/api/v1/accounts", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Accounts_TokenSignedWithOtherKey_Returns401()
    {
        var forged = TestJwt.Create("attacker", "BankAdmin")[..^4] + "AAAA";

        var response = await Client(forged).GetAsync("/api/v1/accounts", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreateAccount_AsCustomer_Returns403AndIsAuditedAsDenied()
    {
        var response = await Client(TestJwt.Create("customer-1", "Customer"))
            .PostAsJsonAsync("/api/v1/accounts", ValidCreateBody(), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        factory.Audit.Records.ShouldContain(r => r.ActorSubjectId == "customer-1" && r.Outcome == AuditOutcome.Denied && r.Action == "CreateAccountCommand");
    }

    [Fact]
    public async Task CreateAccount_UnknownRoleClaim_GrantsNothing()
    {
        var response = await Client(TestJwt.Create("someone", "SuperUser"))
            .PostAsJsonAsync("/api/v1/accounts", ValidCreateBody(), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CreateAccount_InvalidBody_ReturnsValidationProblemDetails()
    {
        var response = await Client(TestJwt.Create("teller-1", "Teller")).PostAsJsonAsync(
            "/api/v1/accounts",
            new { customerId = TestData.KnownCustomer, accountTypeCode = "SAVINGS", currency = "XXX", branchCode = "B" },
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        problem.RootElement.GetProperty("code").GetString().ShouldBe("validation_failed");
        problem.RootElement.GetProperty("errors").TryGetProperty("currency", out _).ShouldBeTrue();
        problem.RootElement.GetProperty("errors").TryGetProperty("branchCode", out _).ShouldBeTrue();
        problem.RootElement.TryGetProperty("correlationId", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task ApiResponses_AreNotCacheable()
    {
        var response = await Client().GetAsync("/api/v1/accounts", TestContext.Current.CancellationToken);

        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [Fact]
    public async Task OpenApiDocument_DescribesAccountsAndBearerScheme()
    {
        var json = await Client().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(json);

        document.RootElement.GetProperty("paths").TryGetProperty("/api/v1/accounts", out _).ShouldBeTrue();
        document.RootElement.GetProperty("components").GetProperty("securitySchemes").TryGetProperty("Bearer", out _).ShouldBeTrue();
    }
}
