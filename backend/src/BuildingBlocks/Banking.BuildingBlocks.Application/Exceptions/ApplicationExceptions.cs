namespace Banking.BuildingBlocks.Application.Exceptions;

/// <summary>The requested resource does not exist, or the caller may not know that it exists.</summary>
public sealed class NotFoundException : Exception
{
    public NotFoundException(string resource, object key)
        : base($"{resource} '{key}' was not found.") => Resource = resource;

    public NotFoundException()
        : base("The resource was not found.") => Resource = "resource";

    public NotFoundException(string message)
        : base(message) => Resource = "resource";

    public NotFoundException(string message, Exception innerException)
        : base(message, innerException) => Resource = "resource";

    public string Resource { get; }
}

/// <summary>The authenticated caller is not allowed to perform the operation.</summary>
public sealed class ForbiddenAccessException : Exception
{
    public ForbiddenAccessException()
        : base("You do not have permission to perform this operation.")
    {
    }

    public ForbiddenAccessException(string message)
        : base(message)
    {
    }

    public ForbiddenAccessException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>The operation conflicts with the current state (for example a stale concurrency token).</summary>
public sealed class ConflictException : Exception
{
    public ConflictException(string code, string message)
        : base(message) => Code = code;

    public ConflictException()
        : this("conflict", "The request conflicts with the current state of the resource.")
    {
    }

    public ConflictException(string message)
        : this("conflict", message)
    {
    }

    public ConflictException(string message, Exception innerException)
        : base(message, innerException) => Code = "conflict";

    public string Code { get; } = "conflict";
}

/// <summary>A dependency the use case needs (another module, an external system) cannot answer.</summary>
public sealed class DependencyUnavailableException : Exception
{
    public DependencyUnavailableException(string dependency, string message)
        : base(message) => Dependency = dependency;

    public DependencyUnavailableException()
        : this("unknown", "A required dependency is unavailable.")
    {
    }

    public DependencyUnavailableException(string message)
        : this("unknown", message)
    {
    }

    public DependencyUnavailableException(string message, Exception innerException)
        : base(message, innerException) => Dependency = "unknown";

    public string Dependency { get; }
}
