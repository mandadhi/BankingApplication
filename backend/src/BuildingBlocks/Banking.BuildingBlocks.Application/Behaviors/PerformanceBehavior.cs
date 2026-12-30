using System.Diagnostics;
using System.Diagnostics.Metrics;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Banking.BuildingBlocks.Application.Behaviors;

/// <summary>
/// Records the duration of every request as an OpenTelemetry histogram and warns about slow requests.
/// </summary>
public sealed partial class PerformanceBehavior<TRequest, TResponse>(
    ILogger<PerformanceBehavior<TRequest, TResponse>> logger,
    ApplicationMetrics metrics)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly TimeSpan SlowRequestThreshold = TimeSpan.FromMilliseconds(500);

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var outcome = "success";
        try
        {
            return await next(cancellationToken);
        }
        catch
        {
            outcome = "failure";
            throw;
        }
        finally
        {
            var elapsed = Stopwatch.GetElapsedTime(started);
            metrics.RecordRequest(typeof(TRequest).Name, outcome, elapsed);
            if (elapsed > SlowRequestThreshold)
            {
                LogSlowRequest(logger, typeof(TRequest).Name, (long)elapsed.TotalMilliseconds);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Slow request {RequestName} took {ElapsedMilliseconds} ms")]
    private static partial void LogSlowRequest(ILogger logger, string requestName, long elapsedMilliseconds);
}

/// <summary>Application-level metrics. Meter name is registered with OpenTelemetry by the observability platform.</summary>
public sealed class ApplicationMetrics : IDisposable
{
    public const string MeterName = "Banking.Application";

    private readonly Meter _meter;
    private readonly Histogram<double> _requestDuration;

    public ApplicationMetrics(IMeterFactory meterFactory)
    {
        _meter = meterFactory.Create(MeterName);
        _requestDuration = _meter.CreateHistogram<double>(
            "banking.application.request.duration",
            unit: "s",
            description: "Duration of MediatR commands and queries.");
    }

    public void RecordRequest(string requestName, string outcome, TimeSpan elapsed) =>
        _requestDuration.Record(
            elapsed.TotalSeconds,
            new KeyValuePair<string, object?>("request.name", requestName),
            new KeyValuePair<string, object?>("request.outcome", outcome));

    public void Dispose() => _meter.Dispose();
}
