using Frappe.Platform.Contracts;

namespace Frappe.Branches.Contracts.Events;

/// <summary>
/// A holiday is near and nobody said what these branches do: whoever talks with the owners asks them. Until they
/// answer, the normal hours count.
/// </summary>
/// <param name="Calendar">The country or the division whose calendar lists it, by its code.</param>
/// <param name="Key">Its key in that calendar, the same every year.</param>
/// <param name="Date">The day it is kept.</param>
/// <param name="BranchIds">The branches that said nothing. One that was put in service later, or moved, comes in a
/// request of its own.</param>
/// <param name="IsReminder">
/// Whether it is the reminder of three days before. A branch may be asked again without being one: it was closed and
/// works again, or its answer counts no more. One that is asked has no answer, though its
/// <see cref="HolidayUnansweredV1"/> arrives later.
/// </param>
[Event("branches.holiday.asked")]
public sealed record HolidayAskedV1(
    string Calendar,
    string Key,
    DateOnly Date,
    IReadOnlyList<Guid> BranchIds,
    bool IsReminder
) : IIntegrationEvent;
