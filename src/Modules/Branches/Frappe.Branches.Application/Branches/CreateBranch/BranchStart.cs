using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Profiles;
using Frappe.Branches.Domain.Schedules;

namespace Frappe.Branches.Application.Branches.CreateBranch;

/// <summary>What a new branch begins with.</summary>
/// <param name="Type">How it is set up.</param>
/// <param name="Offers">The ways of serving.</param>
/// <param name="IsAddressPublic">Whether its address is shown once it has one.</param>
/// <param name="Tags">What it says of itself.</param>
/// <param name="Schedule">The one its own is like. None for one that begins with no hours.</param>
internal sealed record BranchStart(
    BranchType Type,
    IReadOnlyCollection<Service> Offers,
    bool IsAddressPublic,
    IReadOnlyCollection<TagCode> Tags,
    Schedule? Schedule
)
{
    public static BranchStart As(BranchType type) => new(type, type.Proposes, type.ShowsAddress, [], Schedule: null);

    /// <summary>An address that the other one hides may be a home: whoever copies it is not made to remember that.</summary>
    public static BranchStart Like(
        Branch other,
        BranchType itsType,
        BranchProfile? itsProfile,
        Schedule? itsSchedule
    ) => new(itsType, other.Offers, itsType.ShowsAddress && other.IsAddressPublic, itsProfile?.Tags ?? [], itsSchedule);
}
