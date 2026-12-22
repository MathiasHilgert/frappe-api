using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Frappe.Platform.Http;

/// <summary>
/// Converts what a handler returned into the HTTP response. Every helper returns typed results, so an endpoint
/// declares one <c>Results&lt;...&gt;</c> type and the API description lists every response it can give.
/// </summary>
public static class ResultHttpExtensions
{
    /// <summary>200 with the value.</summary>
    public static Results<Ok<T>, ValidationProblem, ProblemHttpResult> ToOk<T>(this Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsSuccess)
            return TypedResults.Ok(result.Value);

        return IsValidation(result.Error) ? new ValidationProblem(result.Error) : Problem(result.Error);
    }

    /// <summary>201 with the value and the full path of the created resource, group prefix included.</summary>
    public static Results<Created<T>, ValidationProblem, ProblemHttpResult> ToCreated<T>(
        this Result<T> result,
        Func<T, string> location
    )
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(location);
        if (result.IsSuccess)
            return TypedResults.Created(new Uri(location(result.Value), UriKind.Relative), result.Value);

        return IsValidation(result.Error) ? new ValidationProblem(result.Error) : Problem(result.Error);
    }

    /// <summary>204.</summary>
    public static Results<NoContent, ValidationProblem, ProblemHttpResult> ToNoContent(this Result result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsSuccess)
            return TypedResults.NoContent();

        return IsValidation(result.Error) ? new ValidationProblem(result.Error) : Problem(result.Error);
    }

    /// <summary>
    /// 202 with the full path of the resource that reports progress: an operation, or the affected resource when
    /// its status shows it.
    /// </summary>
    public static Results<Accepted, ValidationProblem, ProblemHttpResult> ToAccepted(
        this Result result,
        string location
    )
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsSuccess)
            return TypedResults.Accepted(new Uri(location, UriKind.Relative));

        return IsValidation(result.Error) ? new ValidationProblem(result.Error) : Problem(result.Error);
    }

    /// <summary>
    /// 202 with the value, which says itself how the request goes on. There is nothing else to follow.
    /// </summary>
    public static Results<Accepted<T>, ValidationProblem, ProblemHttpResult> ToAcceptedValue<T>(this Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsSuccess)
#pragma warning disable CA2234 // There is no address to give, and only the overload that takes a string accepts none.
            return TypedResults.Accepted((string?)null, result.Value);
#pragma warning restore CA2234

        return IsValidation(result.Error) ? new ValidationProblem(result.Error) : Problem(result.Error);
    }

    /// <summary>Accepts a request whose work goes on elsewhere, where the result says what to follow.</summary>
    public static Results<Accepted, ValidationProblem, ProblemHttpResult> ToAccepted<T>(
        this Result<T> result,
        Func<T, string> location
    )
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(location);
        return result.IsSuccess
            ? Result.Success.ToAccepted(location(result.Value))
            : Result.Failure(result.Error).ToAccepted(string.Empty);
    }

    /// <summary>The 400 of a request record whose <c>ToCommand()</c> failed.</summary>
    public static ValidationProblem ToValidationProblem(this IOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        return new ValidationProblem(outcome.Error);
    }

    private static bool IsValidation(Error error) => error.Kind == ErrorKind.Validation;

    private static ProblemHttpResult Problem(Error error) => TypedResults.Problem(error.ToProblem());
}
