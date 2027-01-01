namespace Frappe.Branches.Application.Branches.GetBranch;

/// <summary>What a branch tells of itself, and how the public reaches it.</summary>
/// <param name="Language">The language it writes in.</param>
/// <param name="Description">What it tells of itself; none when neither it nor its business tells anything.</param>
/// <param name="Tags">What it says it has. What is not here was not said, and is not told as missing.</param>
/// <param name="Contact">How the public reaches it.</param>
/// <param name="Version">What a change of its profile sends back. It is not the one of the branch.</param>
internal sealed record ShownProfile(
    string Language,
    ShownDescription? Description,
    IReadOnlyList<string> Tags,
    BranchContact Contact,
    long Version
);
