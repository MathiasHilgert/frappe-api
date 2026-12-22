using Frappe.Platform.Application.Abstractions;

namespace Frappe.Identity.Application.Codes;

/// <summary>
/// What is the same for every code when the platform runs a request again. A commit may land and its answer be lost:
/// what was done is there, and is neither done nor counted twice.
/// </summary>
internal static class CodeRuns
{
    /// <summary>The name of the try this request makes: the same one however often it runs.</summary>
    public static ValueTask<Guid> NameTryAsync(this IOncePerRun once, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(once);
        return once.RunAsync(nameof(NameTryAsync), _ => ValueTask.FromResult(Guid.CreateVersion7()), cancellationToken);
    }

    /// <summary>
    /// Measures that a code was asked for, once it is committed. What waited for a commit whose answer was lost was
    /// forgotten with it, so whoever finds the code asked for already measures it too.
    /// </summary>
    public static void MeasureAsked(this IAfterCommit afterCommit, CodePurpose purpose)
    {
        ArgumentNullException.ThrowIfNull(afterCommit);
        afterCommit.Run(() => IdentityTelemetry.Code(purpose, CodeOutcome.Asked));
    }
}
