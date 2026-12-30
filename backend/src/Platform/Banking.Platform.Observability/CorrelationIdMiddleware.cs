using System.Diagnostics;
using System.Text.RegularExpressions;
using Banking.BuildingBlocks.Application.Auditing;
using Microsoft.AspNetCore.Http;
using Serilog.Context;

namespace Banking.Platform.Observability;

/// <summary>
/// Accepts a well-formed inbound <c>X-Correlation-ID</c> or falls back to the W3C trace id, echoes it on the
/// response, and pushes it into the log context. Malformed values are ignored to prevent log injection.
/// </summary>
public sealed partial class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-ID";
    internal const string ItemKey = "CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        var inbound = context.Request.Headers[HeaderName].ToString();
        var correlationId = IsValid(inbound)
            ? inbound
            : Activity.Current?.TraceId.ToHexString() ?? context.TraceIdentifier;

        context.Items[ItemKey] = correlationId;
        Activity.Current?.SetTag("correlation.id", correlationId);
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }

    internal static bool IsValid(string? value) => !string.IsNullOrEmpty(value) && AllowedFormat().IsMatch(value);

    [GeneratedRegex("^[A-Za-z0-9\\-_.]{8,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex AllowedFormat();
}

/// <summary>Exposes the current request's correlation id to application code (audit, outbox).</summary>
public sealed class HttpCorrelationContext(IHttpContextAccessor accessor) : ICorrelationContext
{
    public string? CorrelationId =>
        accessor.HttpContext?.Items[CorrelationIdMiddleware.ItemKey] as string ?? Activity.Current?.TraceId.ToHexString();
}
