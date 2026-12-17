namespace Frappe;

/// <summary>
/// Takes a flaky test out of the blocking run while somebody fixes it. It still runs, in a job that blocks nothing,
/// and CI fails once the issue is closed and the mark is still here.
/// </summary>
/// <param name="issue">The number of the open issue that tracks the fix.</param>
internal sealed class QuarantineAttribute(int issue) : CategoryAttribute("Quarantine")
{
    public int Issue { get; } = issue;
}
