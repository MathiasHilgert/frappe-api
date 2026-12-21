using Microsoft.AspNetCore.Mvc;

namespace Frappe.Platform.Http;

/// <summary>A problem that goes away on its own. How long it takes is said in the <c>Retry-After</c> header.</summary>
/// <param name="retryAfter">How long to wait.</param>
public sealed class WaitProblem(TimeSpan retryAfter) : ProblemDetails
{
    // Not public, so it is not written in the body: the host writes the header.
    internal TimeSpan RetryAfter { get; } = retryAfter;
}
