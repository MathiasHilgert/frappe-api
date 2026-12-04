using Frappe.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Frappe.Endpoints;

/// <summary>
/// Turns the result of a handler into the HTTP response, so no endpoint maps an error by hand. A success is 204, 200 or 201; a failure is
/// RFC 9457 problem details whose status comes from the error kind with the highest precedence (404 before 422), with the extensions
/// <c>code</c> (the code of the first error of that kind) and <c>errors</c> (every error, in order, as <see cref="ProblemError"/>).
/// </summary>
public static class ResultHttpExtensions
{
    /// <summary>204 No Content, or the problem details of the failure.</summary>
    public static IResult ToHttpResult(this Result result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result is Failure failure ? Problem(failure.Errors) : TypedResults.NoContent();
    }

    /// <summary>200 OK with the response the endpoint makes of the value, or the problem details of the failure.</summary>
    public static IResult ToHttpResult<T, TResponse>(this Result<T> result, Func<T, TResponse> response)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(response);
        return result is Failure failure ? Problem(failure.Errors) : TypedResults.Ok(response(result.Value));
    }

    /// <summary>
    /// 201 Created with the <c>Location</c> of what the value identifies and the response the endpoint makes of it, or the problem
    /// details of the failure.
    /// </summary>
    public static IResult ToCreated<T, TResponse>(this Result<T> result, Func<T, string> location, Func<T, TResponse> response)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(location);
        ArgumentNullException.ThrowIfNull(response);
        if (result is Failure failure)
        {
            return Problem(failure.Errors);
        }

        var value = result.Value;
        return TypedResults.Created(location(value), response(value));
    }

    /// <summary>The HTTP status of an error kind; a new kind is a compile error here until it has one.</summary>
    private static int StatusOf(Error error) => error switch
    {
        NotFoundError => StatusCodes.Status404NotFound,
        InvalidValueError or RuleViolationError => StatusCodes.Status422UnprocessableEntity,
    };

    /// <summary>The rank of a status among the errors of one failure: the lower answers first.</summary>
    private static int Precedence(int status) => status == StatusCodes.Status404NotFound ? 0 : 1;

    private static ProblemHttpResult Problem(IReadOnlyList<Error> errors)
    {
        var first = errors.MinBy(error => Precedence(StatusOf(error)))!;
        var status = StatusOf(first);
        return TypedResults.Problem(new ProblemDetails
        {
            Status = status,
            Title = ReasonPhrases.GetReasonPhrase(status),
            Extensions =
            {
                ["code"] = first.Code,
                ["errors"] = errors.Select(error => new ProblemError(error.Code, error.Parameters)).ToArray(),
            },
        });
    }
}
