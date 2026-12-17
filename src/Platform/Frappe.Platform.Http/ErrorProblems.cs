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

    public const string NotFoundCode = "platform.request.not_found";

    public const string PreconditionFailedCode = "platform.request.precondition_failed";

    public const string InvalidIfMatchCode = "platform.request.invalid_if_match";

    public const string InvalidIdempotencyKeyCode = "platform.request.invalid_idempotency_key";

    public const string IdempotencyInProgressCode = "platform.request.idempotency_in_progress";

    public const string IdempotencyKeyReusedCode = "platform.request.idempotency_key_reused";

    /// <summary>The one HTTP status of each error kind.</summary>
    public static int StatusOf(ErrorKind kind) =>
        kind switch
        {
            ErrorKind.Validation => StatusCodes.Status400BadRequest,
            ErrorKind.NotFound => StatusCodes.Status404NotFound,
            ErrorKind.Conflict => StatusCodes.Status409Conflict,
            ErrorKind.BusinessRule => StatusCodes.Status422UnprocessableEntity,
            ErrorKind.Unavailable => StatusCodes.Status503ServiceUnavailable,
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
            StatusCodes.Status405MethodNotAllowed => "platform.request.method_not_allowed",
            StatusCodes.Status413PayloadTooLarge => "platform.request.too_large",
            StatusCodes.Status415UnsupportedMediaType => "platform.request.unsupported_media_type",
            StatusCodes.Status429TooManyRequests => RateLimitedCode,
            >= StatusCodes.Status500InternalServerError => UnexpectedCode,
            _ => InvalidRequestCode,
        };

    /// <summary>The problem an expected failure is answered with. A validation error lists every field error.</summary>
    public static ProblemDetails ToProblem(this Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        var problem = Problem(StatusOf(error.Kind), error.Code, error.Message);
        if (error.FieldErrors.Count > 0)
        {
            problem.Extensions[ErrorsMember] = error
                .FieldErrors.Select(field => new FieldProblem(field.Field, field.Code, field.Detail))
                .ToArray();
        }

        return problem;
    }

    /// <summary>A problem the platform itself answers with, outside any handler: a 500, a 429.</summary>
    public static ProblemDetails Problem(int status, string code, string? detail)
    {
        var problem = new ProblemDetails
        {
            Type = TypePrefix + code,
            Title = ProblemTitles.Of(code, status, locale: null),
            Status = status,
            Detail = detail,
        };
        problem.Extensions[CodeMember] = code;
        problem.Extensions[TraceIdMember] = TraceId();
        return problem;
    }

    /// <summary>A problem the platform itself answers with, which carries no detail beyond its status.</summary>
    public static ProblemDetails OfStatus(int status) => Problem(status, CodeOf(status), detail: null);

    /// <summary>The id of the current trace, which is what an operator searches for.</summary>
    public static string? TraceId() => Activity.Current?.TraceId.ToHexString();
}
