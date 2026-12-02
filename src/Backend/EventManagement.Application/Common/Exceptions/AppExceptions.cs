namespace EventManagement.Application.Common.Exceptions;

/// <summary>Resource does not exist (HTTP 404).</summary>
public sealed class NotFoundException : Exception
{
    public NotFoundException(string resource, object key)
        : base($"{resource} '{key}' was not found.")
    {
    }
}

/// <summary>Authenticated user is not allowed to perform the action (HTTP 403).</summary>
public sealed class ForbiddenAccessException : Exception
{
    public ForbiddenAccessException(string message = "You are not allowed to perform this action.")
        : base(message)
    {
    }
}

/// <summary>Request conflicts with current state, e.g. a duplicate booking (HTTP 409).</summary>
public sealed class ConflictException : Exception
{
    public ConflictException(string message) : base(message)
    {
    }
}

/// <summary>Invalid credentials or inactive account (HTTP 401).</summary>
public sealed class AuthenticationFailedException : Exception
{
    public AuthenticationFailedException(string message = "Invalid email or password.") : base(message)
    {
    }
}

/// <summary>Input failed validation (HTTP 400).</summary>
public sealed class RequestValidationException : Exception
{
    public RequestValidationException(IDictionary<string, string[]> errors)
        : base("One or more validation errors occurred.")
    {
        Errors = errors;
    }

    public RequestValidationException(string field, string error)
        : this(new Dictionary<string, string[]> { [field] = new[] { error } })
    {
    }

    public IDictionary<string, string[]> Errors { get; }
}

/// <summary>
/// The database rejected a write because another request changed the same data first
/// (optimistic concurrency) or a unique constraint fired. Services retry on this.
/// </summary>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException(string message, Exception? inner = null) : base(message, inner)
    {
    }
}
