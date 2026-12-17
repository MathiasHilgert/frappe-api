using Frappe.Platform.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>The problems only the platform answers with: 401, 403, 404 before a handler ran, 412.</summary>
internal static class Problems
{
    public static ProblemHttpResult Of(int status) => TypedResults.Problem(ErrorProblems.OfStatus(status));

    public static ProblemHttpResult Of(int status, string code, string detail) =>
        TypedResults.Problem(ErrorProblems.Problem(status, code, detail));

    /// <summary>
    /// A 400 the platform answers before a handler ran. It has the shape of every invalid request: the list of
    /// what is wrong, here the one header or nothing a field could name.
    /// </summary>
    public static ProblemHttpResult Invalid(string code, string detail, string? field = null)
    {
        var problem = ErrorProblems.Problem(StatusCodes.Status400BadRequest, code, detail);
        problem.Extensions[ErrorProblems.ErrorsMember] = field is null
            ? Array.Empty<FieldProblem>()
            : [new FieldProblem(field, code, detail)];
        return TypedResults.Problem(problem);
    }

    /// <summary>
    /// Runs on every problem on its way out, whoever produced it: an exception, a 404 with no body, a handler. It
    /// never carries internal detail and always carries the trace an operator can search for.
    /// </summary>
    public static void Complete(ProblemDetailsContext context)
    {
        var http = context.HttpContext;
        var problem = context.ProblemDetails;
        var status = problem.Status ?? http.Response.StatusCode;
        problem.Extensions[ErrorProblems.TraceIdMember] = ErrorProblems.TraceId() ?? http.TraceIdentifier;
        if (status == StatusCodes.Status500InternalServerError)
            problem.Detail = null;

        // A problem the framework wrote (no route, wrong method, an exception) gets a code like any other.
        if (!problem.Extensions.TryGetValue(ErrorProblems.CodeMember, out var code))
        {
            code = ErrorProblems.CodeOf(status);
            problem.Type = ErrorProblems.TypePrefix + code;
            problem.Extensions[ErrorProblems.CodeMember] = code;
        }

        // The title is for people and follows the request's language; the code is what a client reads, and the
        // detail stays in English for developers.
        var locale = http.Features.Get<RequestLocale>()?.Current.Value;
        problem.Title = ProblemTitles.Of(code as string, status, locale) ?? problem.Title;

        // Every 400 has the shape of an invalid request, also the one the framework answers when it cannot read a
        // body: the list of invalid fields is there, empty.
        if (status == StatusCodes.Status400BadRequest)
            problem.Extensions.TryAdd(ErrorProblems.ErrorsMember, Array.Empty<FieldProblem>());
    }

    public static async Task WriteAsync(HttpContext context, int status)
    {
        context.Response.StatusCode = status;
        await context
            .RequestServices.GetRequiredService<IProblemDetailsService>()
            .TryWriteAsync(
                new ProblemDetailsContext { HttpContext = context, ProblemDetails = ErrorProblems.OfStatus(status) }
            );
    }
}
