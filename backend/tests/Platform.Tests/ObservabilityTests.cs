using Banking.Platform.Observability;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace Platform.Tests;

public sealed class ObservabilityTests
{
    [Theory]
    [InlineData("4bf92f3577b34da6a3ce929d0e0e4736", true)]
    [InlineData("req-2026-01-15.abc_1", true)]
    [InlineData("short", false)]
    [InlineData("bad value with spaces", false)]
    [InlineData("line\nbreak-injection-attempt", false)]
    [InlineData("", false)]
    public void CorrelationId_OnlyWellFormedValuesAreAccepted(string value, bool expected) =>
        CorrelationIdMiddleware.IsValid(value).ShouldBe(expected);

    [Fact]
    public async Task CorrelationIdMiddleware_MalformedInbound_IsReplaced()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = "bad value\r\nX-Injected: 1";
        string? seen = null;
        var middleware = new CorrelationIdMiddleware(ctx =>
        {
            seen = ctx.Items["CorrelationId"] as string;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context);

        seen.ShouldNotBeNull();
        seen.ShouldNotContain(" ");
    }

    [Theory]
    [InlineData("123456789012", "********9012")]
    [InlineData("1234", "****")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Masker_ShowsOnlyLastFourCharacters(string? input, string expected) =>
        SensitiveDataMasker.MaskTrailing(input).ShouldBe(expected);
}
