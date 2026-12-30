using System.Collections.Concurrent;
using System.Reflection;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Security;
using MediatR;

namespace Banking.BuildingBlocks.Application.Behaviors;

/// <summary>
/// Enforces the permission declared with <see cref="RequiresPermissionAttribute"/>. Requests without the attribute
/// are rejected: authorization is opt-out-impossible. Resource-level checks (ownership, branch) happen in handlers,
/// where the resource is known.
/// </summary>
public sealed class AuthorizationBehavior<TRequest, TResponse>(ICurrentUser currentUser)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly ConcurrentDictionary<Type, RequiresPermissionAttribute?> AttributeCache = new();

    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var requirement = AttributeCache.GetOrAdd(typeof(TRequest), t => t.GetCustomAttribute<RequiresPermissionAttribute>())
            ?? throw new InvalidOperationException(
                $"{typeof(TRequest).Name} does not declare [RequiresPermission]. Every request must declare its permission.");

        if (!currentUser.IsAuthenticated)
        {
            throw new ForbiddenAccessException("Authentication is required.");
        }

        if (!currentUser.HasPermission(requirement.Permission))
        {
            throw new ForbiddenAccessException();
        }

        return next(cancellationToken);
    }
}
