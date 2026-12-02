namespace Skill.Extraction.Tool.Api.Common.Errors;

/// <summary>
/// Base type for errors whose message is safe to return to API callers.
/// </summary>
public abstract class ApiException(string message, Exception? innerException = null) : Exception(message, innerException)
{
    public abstract int StatusCode { get; }
    public abstract string Title { get; }
}

/// <summary>Input or domain rule violation (400).</summary>
public sealed class ValidationFailedException(string message) : ApiException(message)
{
    public override int StatusCode => StatusCodes.Status400BadRequest;
    public override string Title => "Validation failed";
}

/// <summary>The request conflicts with the current state, e.g. a duplicate email (409).</summary>
public sealed class ConflictException(string message, Exception? innerException = null) : ApiException(message, innerException)
{
    public override int StatusCode => StatusCodes.Status409Conflict;
    public override string Title => "Conflict";
}

/// <summary>The If-Match version does not match the stored version (412).</summary>
public sealed class PreconditionFailedException(string message, Exception? innerException = null) : ApiException(message, innerException)
{
    public override int StatusCode => StatusCodes.Status412PreconditionFailed;
    public override string Title => "Precondition failed";
}

/// <summary>A conditional request header such as If-Match is required (428).</summary>
public sealed class PreconditionRequiredException(string message) : ApiException(message)
{
    public override int StatusCode => StatusCodes.Status428PreconditionRequired;
    public override string Title => "Precondition required";
}

/// <summary>The request was well-formed but its content could not be processed (422).</summary>
public sealed class UnprocessableContentException(string message) : ApiException(message)
{
    public override int StatusCode => StatusCodes.Status422UnprocessableEntity;
    public override string Title => "Unprocessable content";
}

/// <summary>
/// A downstream dependency failed (502). The message is safe for callers;
/// diagnostic details must be logged, never put in the message.
/// </summary>
public sealed class ExternalServiceException(string message, Exception? innerException = null) : ApiException(message, innerException)
{
    public override int StatusCode => StatusCodes.Status502BadGateway;
    public override string Title => "Upstream service error";
}
