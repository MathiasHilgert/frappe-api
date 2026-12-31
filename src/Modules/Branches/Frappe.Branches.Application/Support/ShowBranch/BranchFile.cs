using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Holidays;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Contracts.Data;
using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Application.Support.ShowBranch;

/// <summary>
/// A branch as support sees it. Its address, its contact and the places of its stops are not in it: only whether it has
/// them. The rest is what its owners see, also why it is closed on each day, which <paramref name="Schedule"/> does not
/// tell: that one is what other modules hear.
/// </summary>
internal sealed record BranchFile(
    Guid Id,
    string Name,
    BranchState State,
    bool IsBusinessActive,
    string Type,
    IReadOnlyList<Service> Offers,
    string Country,
    string Locality,
    string? Neighbourhood,
    bool HasAddress,
    bool IsAddressPublic,
    bool IsReached,
    IReadOnlyList<Missing> Missing,
    string Currency,
    string Language,
    IReadOnlyList<string> Tags,
    ShownDescription? Description,
    DateTimeOffset? LaunchedAt,
    DateOnly? LastDay,
    DateTimeOffset? ClosedForGoodAt,
    string? ClosingReason,
    ShownOpening Opening,
    IReadOnlyList<ShownPendingHoliday> PendingHolidays,
    ScheduleData Schedule,
    IReadOnlyList<ShownDate> SpecialDates,
    IReadOnlyList<ShownPeriod> Periods,
    IReadOnlyList<LiveChangeResponse> Live,
    int Limit,
    int Counted
);
