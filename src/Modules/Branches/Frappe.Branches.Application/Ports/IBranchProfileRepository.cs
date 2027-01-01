using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Profiles;

namespace Frappe.Branches.Application.Ports;

internal interface IBranchProfileRepository
{
    void Add(BranchProfile profile);

    /// <summary>
    /// What a branch tells of itself, with its row held until the work ends; none when there is no such branch. What
    /// holds the row of the branch too holds that one first, and the one of the schedule after both.
    /// </summary>
    Task<BranchProfile?> HoldAsync(BranchId branch, CancellationToken cancellationToken);
}
