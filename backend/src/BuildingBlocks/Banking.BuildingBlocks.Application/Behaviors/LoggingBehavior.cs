using MediatR;
using Microsoft.Extensions.Logging;

namespace Banking.BuildingBlocks.Application.Behaviors;

/// <summary>
/// Logs the start and outcome of every request by type name only. Request payloads are never logged: they can
/// contain personal data and full account numbers.
/// </summary>
public sealed partial class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        LogHandling(logger, requestName);
        try
        {
            var response = await next(cancellationToken);
            LogHandled(logger, requestName);
            return response;
        }
        catch (Exception ex)
        {
            LogFailed(logger, requestName, ex.GetType().Name);
            throw;
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Handling {RequestName}")]
    private static partial void LogHandling(ILogger logger, string requestName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Handled {RequestName}")]
    private static partial void LogHandled(ILogger logger, string requestName);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{RequestName} failed with {ExceptionType}")]
    private static partial void LogFailed(ILogger logger, string requestName, string exceptionType);
}
