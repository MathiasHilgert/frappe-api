using Frappe.Platform.Triggers;
using Microsoft.AspNetCore.Http;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>Writes a response exactly as it was captured, the first time and on every replay.</summary>
internal sealed class StoredResult(IdempotentResponse response, bool isReplay) : IResult, IStatusCodeHttpResult
{
    public const string ReplayedHeader = "Idempotent-Replayed";

    public int? StatusCode => response.StatusCode;

    public async Task ExecuteAsync(HttpContext httpContext)
    {
        httpContext.Response.StatusCode = response.StatusCode;
        foreach (var (name, value) in response.Headers)
            httpContext.Response.Headers[name] = value;

        if (isReplay)
            httpContext.Response.Headers[ReplayedHeader] = "true";

        if (!response.Body.IsEmpty)
            await httpContext.Response.Body.WriteAsync(response.Body, httpContext.RequestAborted);
    }
}
