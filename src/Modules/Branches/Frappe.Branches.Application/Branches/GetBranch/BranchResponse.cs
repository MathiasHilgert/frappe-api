using Frappe.Branches.Application.Holidays;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Branches.Application.Branches.GetBranch;

/// <summary>A branch, whole.</summary>
/// <param name="Id">What names it in every route.</param>
/// <param name="State">Where it is in its life. Being closed now is another thing.</param>
/// <param name="IsBusinessActive">Whether its business works. While it does not, no branch of it does.</param>
/// <param name="Name">What it is called next to the name of its business.</param>
/// <param name="Type">How it is set up: a code of <c>/v1/branch-options</c>.</param>
/// <param name="Offers">The ways it serves.</param>
/// <param name="Country">Its country, by its ISO 3166-1 code. It never changes.</param>
/// <param name="Locality">Its city or its town.</param>
/// <param name="Neighbourhood">The area it says it is in.</param>
/// <param name="Address">Where it is; none when nobody said it, and for a food truck.</param>
/// <param name="IsAddressPublic">Whether others see more of its address than its city.</param>
/// <param name="Currency">The money it works in, by its ISO 4217 code.</param>
/// <param name="Language">The language it writes in.</param>
/// <param name="Description">What it tells of itself; none when neither it nor its business tells anything.</param>
/// <param name="Tags">What it says it has. What is not here was not said, and is not told as missing.</param>
/// <param name="Contact">How the public reaches it.</param>
/// <param name="Missing">What it lacks to be put in service, all of it.</param>
/// <param name="LastDay">The last day of work it serves, when somebody chose one.</param>
/// <param name="ClosingReason">Why it closed, or is about to. No customer sees it.</param>
/// <param name="Opening">Whether it is open now.</param>
/// <param name="Schedule">Everything loaded about its time.</param>
/// <param name="PendingHolidays">The holidays that are near and nobody said anything of, the next one first.</param>
/// <param name="Permissions">What the caller may do with it now. Whoever may edit branches may always hide the address
/// of one, also closed for good.</param>
/// <param name="Version">What a change of it sends back.</param>
internal sealed record BranchResponse(
    Guid Id,
    BranchState State,
    bool IsBusinessActive,
    string Name,
    string Type,
    IReadOnlyList<Service> Offers,
    string Country,
    NamedLocality Locality,
    string? Neighbourhood,
    ShownAddress? Address,
    bool IsAddressPublic,
    string Currency,
    string Language,
    ShownDescription? Description,
    IReadOnlyList<string> Tags,
    BranchContact Contact,
    IReadOnlyList<Missing> Missing,
    DateOnly? LastDay,
    string? ClosingReason,
    ShownOpening Opening,
    ShownSchedule Schedule,
    IReadOnlyList<ShownPendingHoliday> PendingHolidays,
    IReadOnlyList<string> Permissions,
    long Version
) : IRevised
{
    // What its business, its hours and Geo say changes apart from it: none of that makes an edit of the branch stale.
    string IRevised.Revision =>
        $"{State}:{IsBusinessActive}:{Locality.Name}:{Schedule.Version}:{Schedule.TimeZone}:{Schedule.Live.Count}:{Opening}:{string.Join(',', PendingHolidays)}:{string.Join(',', Missing)}:{string.Join(',', Permissions)}\n{Contact.Inherited}\n{Description?.Language}\n{Description?.Text}";
}
