namespace ClinicHub.Api.Common.Errors;

/// <summary>Base type for expected, client-facing errors. Mapped to ProblemDetails by <see cref="GlobalExceptionHandler"/>.</summary>
public abstract class AppException(string message) : Exception(message)
{
    public abstract int StatusCode { get; }
    public abstract string Title { get; }
}

public sealed class NotFoundException(string resource, object key)
    : AppException($"{resource} '{key}' was not found.")
{
    public override int StatusCode => StatusCodes.Status404NotFound;
    public override string Title => "Resource not found";
}

public sealed class ConflictException(string message) : AppException(message)
{
    public override int StatusCode => StatusCodes.Status409Conflict;
    public override string Title => "Conflict";
}

/// <summary>The request is well-formed but violates a business rule (e.g. cancelling too late).</summary>
public sealed class BusinessRuleException(string message) : AppException(message)
{
    public override int StatusCode => StatusCodes.Status422UnprocessableEntity;
    public override string Title => "Business rule violation";
}

public sealed class ForbiddenException(string message = "You are not allowed to perform this action.")
    : AppException(message)
{
    public override int StatusCode => StatusCodes.Status403Forbidden;
    public override string Title => "Forbidden";
}

public sealed class UnauthorizedException(string message) : AppException(message)
{
    public override int StatusCode => StatusCodes.Status401Unauthorized;
    public override string Title => "Unauthorized";
}

/// <summary>A transient infrastructure failure the client may retry (nothing was persisted).</summary>
public sealed class ServiceUnavailableException(string message) : AppException(message)
{
    public override int StatusCode => StatusCodes.Status503ServiceUnavailable;
    public override string Title => "Service temporarily unavailable";
}
