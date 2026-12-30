using System.Net;
using System.Text.Json;
using Shouldly;

namespace AccountManagement.Api.Tests;

public sealed class RateLimitedApiFactory : BankingApiFactory
{
    protected override IDictionary<string, string?> Settings => new Dictionary<string, string?> { ["RateLimiting:ReadPermitsPerMinute"] = "3" };
}

public sealed class RateLimitingTests(RateLimitedApiFactory factory) : IClassFixture<RateLimitedApiFactory>
{
    [Fact]
    public async Task ExceedingReadLimit_Returns429ProblemDetails()
    {
        var client = factory.CreateClient();
        HttpResponseMessage? rejected = null;
        for (var i = 0; i < 5 && rejected is null; i++)
        {
            var response = await client.GetAsync("/api/v1/accounts", TestContext.Current.CancellationToken);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                rejected = response;
            }
        }

        rejected.ShouldNotBeNull();
        rejected.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        rejected.Headers.RetryAfter.ShouldNotBeNull();
        using var body = JsonDocument.Parse(await rejected.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("code").GetString().ShouldBe("rate_limited");
    }

    [Fact]
    public async Task HealthEndpoints_AreNotRateLimited()
    {
        var client = factory.CreateClient();
        for (var i = 0; i < 6; i++)
        {
            (await client.GetAsync("/health/live", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }
}
