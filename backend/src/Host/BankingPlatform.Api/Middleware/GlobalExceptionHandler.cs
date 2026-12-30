using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Domain;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace BankingPlatform.Api.Middleware;

/// <summary>
/// Maps exceptions to RFC 9457 problem details. Only messages of expected, client-facing exceptions are returned;
/// unexpected exceptions produce a generic 500 with a correlation id and are logged server-side.
/// </summary>
internal sealed partial class GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            ValidationException ex => Validation(ex),
            NotFoundException ex => Problem(StatusCodes.Status404NotFound, "Resource not found", ex.Message, "not_found"),
            ForbiddenAccessException ex => Problem(StatusCodes.Status403Forbidden, "Forbidden", ex.Message, "forbidden"),
            ConflictException ex => Problem(StatusCodes.Status409Conflict, "Conflict", ex.Message, ex.Code),
            DomainException ex => Problem(StatusCodes.Status422UnprocessableEntity, "Business rule violated", ex.Message, ex.Code),
            DependencyUnavailableException ex => Problem(StatusCodes.Status503ServiceUnavailable, "Dependency unavailable", ex.Message, "dependency_unavailable"),
            BadHttpRequestException ex => Problem(ex.StatusCode, "Bad request", "The request could not be read.", "bad_request"),
            OperationCanceledException when httpContext.RequestAborted.IsCancellationRequested => null,
            _ => Problem(StatusCodes.Status500InternalServerError, "Unexpected error", "An unexpected error occurred. Quote the correlation id when reporting it.", "internal_error"),
        };

        if (problem is null)
        {
            // Client went away; nothing to write.
            return true;
        }

        if (problem.Status >= 500)
        {
            LogUnhandled(logger, exception, problem.Status ?? 500);
        }
        else
        {
            LogHandled(logger, exception.GetType().Name, problem.Status ?? 400);
        }

        httpContext.Response.StatusCode = problem.Status ?? 500;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private static ProblemDetails Validation(ValidationException exception)
    {
        var errors = exception.Errors
            .GroupBy(e => string.IsNullOrEmpty(e.PropertyName) ? "request" : char.ToLowerInvariant(e.PropertyName[0]) + e.PropertyName[1..])
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());
        var problem = new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Validation failed",
            Detail = "One or more fields are invalid.",
        };
        problem.Extensions["code"] = "validation_failed";
        return problem;
    }

    private static ProblemDetails Problem(int status, string title, string detail, string code)
    {
        var problem = new ProblemDetails { Status = status, Title = title, Detail = detail };
        problem.Extensions["code"] = code;
        return problem;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception, responding {StatusCode}")]
    private static partial void LogUnhandled(ILogger logger, Exception exception, int statusCode);

    [LoggerMessage(Level = LogLevel.Information, Message = "{ExceptionType} mapped to {StatusCode}")]
    private static partial void LogHandled(ILogger logger, string exceptionType, int statusCode);
}
