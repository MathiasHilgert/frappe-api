using System.Diagnostics;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Frappe.Platform.Http;

/// <summary>How an <see cref="Error"/> looks over HTTP: Problem Details (RFC 9457) with the platform's members.</summary>
public static class ErrorProblems
{
    public const string TypePrefix = "urn:frappe:error:";

    public const string CodeMember = "code";

    public const string TraceIdMember = "traceId";

    public const string ErrorsMember = "errors";

    /// <summary>The code of the 500 an unexpected exception produces. It carries no internal detail.</summary>
    public const string UnexpectedCode = "platform.unexpected";

    /// <summary>The code of a request the framework rejected for a reason that has no code of its own.</summary>
    public const string InvalidRequestCode = Error.InvalidRequestCode;

    /// <summary>The code of a 429.</summary>
    public const string RateLimitedCode = "platform.request.rate_limited";

    public const string UnauthenticatedCode = "platform.request.unauthenticated";

    public const string ForbiddenCode = "platform.request.forbidden";

    /// <summary>The code of the 403 that goes away once the person proves who they are again.</summary>
    public const string ReauthenticationRequiredCode = "platform.request.reauthentication_required";

    public const string NotFoundCode = "platform.request.not_found";

    public const string MethodNotAllowedCode = "platform.request.method_not_allowed";

    public const string TooLargeCode = "platform.request.too_large";

    public const string UnsupportedMediaTypeCode = "platform.request.unsupported_media_type";

    public const string PreconditionFailedCode = "platform.request.precondition_failed";

    /// <summary>The code of a 428: the endpoint changes only what the caller has seen, and the caller does not say.</summary>
    public const string PreconditionRequiredCode = "platform.request.precondition_required";

    public const string InvalidIfMatchCode = "platform.request.invalid_if_match";

    public const string InvalidIdempotencyKeyCode = "platform.request.invalid_idempotency_key";

    /// <summary>The one HTTP status of each error kind.</summary>
    public static int StatusOf(ErrorKind kind) =>
        kind switch
        {
            ErrorKind.Validation => StatusCodes.Status400BadRequest,
            ErrorKind.NotFound => StatusCodes.Status404NotFound,
            ErrorKind.Conflict => StatusCodes.Status409Conflict,
            ErrorKind.BusinessRule => StatusCodes.Status422UnprocessableEntity,
            ErrorKind.Unavailable => StatusCodes.Status503ServiceUnavailable,
            ErrorKind.TooSoon => StatusCodes.Status429TooManyRequests,
            ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown error kind."),
        };

    /// <summary>The code of a problem that no handler produced, by its status.</summary>
    public static string CodeOf(int status) =>
        status switch
        {
            StatusCodes.Status401Unauthorized => UnauthenticatedCode,
            StatusCodes.Status403Forbidden => ForbiddenCode,
            StatusCodes.Status404NotFound => NotFoundCode,
            StatusCodes.Status412PreconditionFailed => PreconditionFailedCode,
            StatusCodes.Status405MethodNotAllowed => MethodNotAllowedCode,
            StatusCodes.Status413PayloadTooLarge => TooLargeCode,
            StatusCodes.Status415UnsupportedMediaType => UnsupportedMediaTypeCode,
            StatusCodes.Status428PreconditionRequired => PreconditionRequiredCode,
            StatusCodes.Status429TooManyRequests => RateLimitedCode,
            >= StatusCodes.Status500InternalServerError => UnexpectedCode,
            _ => InvalidRequestCode,
        };

    /// <summary>
    /// What is wrong with a request that no handler answered, by its status. Every problem carries a detail: it is
    /// in English and for a developer, never for a person, who reads the title.
    /// </summary>
    public static string DetailOf(int status) =>
        status switch
        {
            StatusCodes.Status400BadRequest =>
                "The request could not be read: its body, route or query is not what this endpoint takes.",
            StatusCodes.Status401Unauthorized => "The request carries no session, or one that is no longer valid.",
            StatusCodes.Status403Forbidden => "The caller may not do this.",
            StatusCodes.Status404NotFound => "There is nothing at this address, or the caller may not know of it.",
            StatusCodes.Status405MethodNotAllowed => "This address does not take this method.",
            StatusCodes.Status412PreconditionFailed =>
                "The resource is at another version than the one If-Match names.",
            StatusCodes.Status413PayloadTooLarge => "The body is larger than this endpoint takes.",
            StatusCodes.Status415UnsupportedMediaType => "The Content-Type of the body is not one this endpoint takes.",
            StatusCodes.Status428PreconditionRequired =>
                "This endpoint needs If-Match with the version of what it changes, such as \"7\": the ETag of the resource, or the version of the part of it that this endpoint changes.",
            StatusCodes.Status429TooManyRequests =>
                "Too many requests: wait the seconds Retry-After says, then send it again.",
            StatusCodes.Status503ServiceUnavailable =>
                "Something this request needs is out of reach: wait the seconds Retry-After says, then send it again.",
            >= StatusCodes.Status500InternalServerError =>
                "Something failed that should not have: the traceId finds it in the logs.",
            _ => "The request could not be answered.",
        };

    /// <summary>The problem an expected failure is answered with. A validation error lists every field error.</summary>
    public static ProblemDetails ToProblem(this Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        var problem = Fill(
            error.RetryAfter is { } wait ? new WaitProblem(wait) : new ProblemDetails(),
            StatusOf(error.Kind),
            error.Code,
            error.Message
        );
        if (error.FieldErrors.Count > 0)
        {
            problem.Extensions[ErrorsMember] = error
                .FieldErrors.Take(RequestValidator.MaxErrors)
                .Select(field => FieldProblem.Of(field.Field, field.Code, field.Detail))
                .ToArray();
        }

        return problem;
    }

    /// <summary>
    /// A problem the platform itself answers with, outside any handler: a 500, a 429. With no detail of its own it
    /// carries the one of its status.
    /// </summary>
    public static ProblemDetails Problem(int status, string code, string? detail) =>
        Fill(new ProblemDetails(), status, code, detail);

    /// <summary>A problem the platform itself answers with, which carries no detail beyond its status.</summary>
    public static ProblemDetails OfStatus(int status) => Problem(status, CodeOf(status), detail: null);

    /// <summary>The id of the current trace, which is what an operator searches for.</summary>
    public static string? TraceId() => Activity.Current?.TraceId.ToHexString();

    private static ProblemDetails Fill(ProblemDetails problem, int status, string code, string? detail)
    {
        problem.Type = TypePrefix + code;
        problem.Title = ProblemTitles.Of(code, status, locale: null);
        problem.Status = status;
        problem.Detail = detail ?? DetailOf(status);
        problem.Extensions[CodeMember] = code;
        problem.Extensions[TraceIdMember] = TraceId();
        return problem;
    }
}
