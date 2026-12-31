using Frappe.Platform.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>The problems the platform answers with in place of a handler: 401, 403 and 404 before one ran, and 412.</summary>
internal static class Problems
{
    private const string UnreadableField =
        "The value could not be read: the JSON breaks here, it is of another type than the field takes, the request has no such field, or it is sent twice.";

    /// <summary>What the framework writes between the name of the .NET type and the names of the fields.</summary>
    private const string MissingFields = " was missing required properties including: ";

    private const char Quote = '\'';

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
            : [FieldProblem.Of(field, code, detail)];
        return TypedResults.Problem(problem);
    }

    /// <summary>
    /// Runs on every problem on its way out, whoever produced it: an exception, a 404 with no body, a handler. It
    /// never carries internal detail and always carries the trace an operator can search for.
    /// </summary>
    public static void Complete(ProblemDetailsContext context)
    {
        var http = context.HttpContext;
        if (context.ProblemDetails is HttpValidationProblemDetails unread)
            context.ProblemDetails = Unreadable(unread);

        var problem = context.ProblemDetails;
        var status = problem.Status ?? http.Response.StatusCode;
        problem.Extensions[ErrorProblems.TraceIdMember] = ErrorProblems.TraceId() ?? http.TraceIdentifier;

        // A server error says nothing of what failed, whatever wrote it; any other problem with no detail of its
        // own gets the one of its status, so a client always finds one.
        if (status >= StatusCodes.Status500InternalServerError && status != StatusCodes.Status503ServiceUnavailable)
            problem.Detail = ErrorProblems.DetailOf(status);
        else
            problem.Detail ??= ErrorProblems.DetailOf(status);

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
        var titles = http.RequestServices.GetRequiredService<ErrorTitles>();
        problem.Title = titles.Of(code as string, status, locale)
            ?? ProblemTitles.Of(code: null, status < 500 ? 400 : 500, locale);
        if (
            problem.Extensions.TryGetValue(ErrorProblems.ErrorsMember, out var listed)
            && listed is FieldProblem[] fields
        )
        {
            problem.Extensions[ErrorProblems.ErrorsMember] = fields
                .Select(one => one with { Title = titles.Of(one.Code, StatusCodes.Status400BadRequest, locale)! })
                .ToArray();
        }

        // Every 400 has the shape of an invalid request: one that names no field (a route, a query, a body that
        // is not JSON at all) carries the list of invalid fields, empty.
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

    /// <summary>
    /// The fields a message of the framework says did not come. What comes before them is the name of a type.
    /// </summary>
    internal static IReadOnlyList<string> MissingIn(string message)
    {
        var start = message.IndexOf(MissingFields, StringComparison.Ordinal);

        // Between quotes, whatever goes between one and the next in the language of the server.
        return start < 0
            ? []
            : [.. message[(start + MissingFields.Length)..].Split(Quote).Where((_, index) => index % 2 == 1)];
    }

    /// <summary>
    /// The framework answers a body it cannot read with a list of its own: messages by JSON path, which name .NET
    /// types. Written as it comes, the answer would carry <c>errors</c> twice. This is the same problem in the
    /// platform's shape: each path that names a field becomes one invalid field, and so does each field that did not
    /// come. No message of the framework goes out.
    /// </summary>
    private static ProblemDetails Unreadable(HttpValidationProblemDetails unread)
    {
        ProblemDetails problem = new() { Status = unread.Status, Instance = unread.Instance };
        foreach (var (name, value) in unread.Extensions)
            problem.Extensions[name] = value;

        problem.Extensions[ErrorProblems.ErrorsMember] = unread
            .Errors.SelectMany(error => FieldsOf(FieldOf(error.Key), error.Value))
            .ToArray();
        return problem;
    }

    /// <summary>
    /// What is wrong at a path: what did not come in that object, or the field itself when it is one.
    /// </summary>
    private static IEnumerable<FieldProblem> FieldsOf(string? field, string[] messages)
    {
        string[] missing = [.. messages.SelectMany(MissingIn).Select(name => field is null ? name : $"{field}.{name}")];
        if (missing.Length > 0)
            return missing.Select(name =>
                FieldProblem.Of(name, RequestErrors.FieldRequiredCode, $"'{name}' is required.")
            );

        return field is null ? [] : [FieldProblem.Of(field, RequestErrors.FieldUnreadableCode, UnreadableField)];
    }

    /// <summary>The path of a field as the platform writes it, <c>parts[0].quantity</c>, from a JSON path.</summary>
    private static string? FieldOf(string path)
    {
        var field = path.StartsWith('$', StringComparison.Ordinal) ? path[1..].TrimStart('.') : path;
        return field.Length == 0 ? null : field;
    }
}
