using Frappe.Branches.Domain.Profiles;

namespace Frappe.Branches.Application.Branches;

/// <summary>A branch as it is stored, with what it tells of itself, all of it of the same moment.</summary>
/// <param name="Stored">The branch and everything about its time.</param>
/// <param name="Profile">What it tells of itself and how it is reached.</param>
internal sealed record WholeBranch(StoredBranch Stored, BranchProfile Profile);
