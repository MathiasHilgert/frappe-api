using Frappe.Platform.Contracts;

namespace Frappe.Branches.Contracts.Events;

/// <summary>
/// What a branch said of a holiday counts no more: somebody changed that day. Its schedule says when it opens then, and nobody said
/// anything else yet. It may be of an answer that was not told, given before the branch worked: there is nothing to do then.
/// </summary>
/// <param name="Calendar">The country or the division whose calendar lists it, by its code.</param>
/// <param name="Key">Its key in that calendar, the same every year.</param>
/// <param name="Date">The day it is kept.</param>
/// <param name="BranchId">The branch.</param>
[Event("branches.holiday.unanswered")]
public sealed record HolidayUnansweredV1(string Calendar, string Key, DateOnly Date, Guid BranchId) : IIntegrationEvent;
