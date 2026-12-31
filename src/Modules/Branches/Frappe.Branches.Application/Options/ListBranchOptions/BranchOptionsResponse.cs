namespace Frappe.Branches.Application.Options.ListBranchOptions;

/// <summary>What there is to choose from, each list in its order and in the language of whoever reads.</summary>
/// <param name="Types">How a branch is set up.</param>
/// <param name="Tags">What it says it has.</param>
/// <param name="Moments">The moments of the day it may give hours to.</param>
/// <param name="Reasons">Why it closes.</param>
internal sealed record BranchOptionsResponse(
    IReadOnlyList<BranchTypeOption> Types,
    IReadOnlyList<TagOption> Tags,
    IReadOnlyList<MomentOption> Moments,
    IReadOnlyList<ReasonOption> Reasons
);
