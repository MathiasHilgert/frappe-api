using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support;

/// <summary>
/// The commit of a command may land and its answer be lost. The platform then runs all of it again, and the business says that
/// it is suspended already, or erased: whoever ran it would be told that it failed.
/// </summary>
internal static class SupportRuns
{
    /// <summary>
    /// What to answer: what was said the first time, when this is an attempt after it. One that finds nothing to do any more
    /// changes nothing, and one that finds the business as it was does the same again.
    /// </summary>
    public static ValueTask<T> SayAsync<T>(this IOncePerRun once, T outcome, CancellationToken cancellationToken)
        where T : class, IOutcome => once.RunAsync("Said", _ => ValueTask.FromResult(outcome), cancellationToken);
}
