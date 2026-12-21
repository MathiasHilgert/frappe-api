using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>
/// Writes the problem of a request whose <c>Accept</c> takes no JSON. The framework's writer steps aside for it, and
/// the answer would then go out with no body, or as an endpoint wrote it, past <see cref="Problems.Complete"/>. An
/// error may be answered in a type the client did not ask for (RFC 9110, 15.5.7), and it is worth more than nothing.
/// </summary>
internal sealed class ProblemWriter(IOptions<ProblemDetailsOptions> options) : IProblemDetailsWriter
{
    public bool CanWrite(ProblemDetailsContext context) => true;

    public ValueTask WriteAsync(ProblemDetailsContext context)
    {
        var response = context.HttpContext.Response;
        context.ProblemDetails.Status ??= response.StatusCode;
        options.Value.CustomizeProblemDetails?.Invoke(context);
        return new ValueTask(
            response.WriteAsJsonAsync(
                context.ProblemDetails,
                context.ProblemDetails.GetType(),
                options: null,
                contentType: "application/problem+json",
                context.HttpContext.RequestAborted
            )
        );
    }
}
