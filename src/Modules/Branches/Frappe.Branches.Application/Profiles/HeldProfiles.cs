using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Profiles;

/// <summary>Brings the profile that somebody is about to change.</summary>
internal sealed class HeldProfiles(
    IBranchProfileRepository profiles,
    IBranchReader branches,
    BranchDays days,
    TimeProvider time
)
{
    /// <summary>
    /// Holds the profile first and looks at its branch after: whoever puts it in service holds this row too, so by now
    /// either they are done or they wait for this contact.
    /// </summary>
    public async ValueTask<Result<HeldProfile>> HoldAsync(BranchId id, CancellationToken cancellationToken)
    {
        if (await profiles.HoldAsync(id, cancellationToken) is not { } profile)
            return BranchErrors.NotFound(id);

        if (await branches.FindBranchAsync(id, cancellationToken) is not { Branch: var branch })
            return BranchErrors.NotFound(id);

        var now = time.GetUtcNow();
        return new HeldProfile(profile, branch, await days.TodayOfAsync(branch, now, cancellationToken), now);
    }
}
