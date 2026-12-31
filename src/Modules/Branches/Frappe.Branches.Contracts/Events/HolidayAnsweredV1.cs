using Frappe.Platform.Contracts;

namespace Frappe.Branches.Contracts.Events;

/// <summary>
/// Somebody said what a branch does on a holiday, or changed it. What it opens at goes in its schedule: "as usual" changes nothing
/// there, and is known only by this. It counts until another one, a <see cref="HolidayUnansweredV1"/>, or the closure of the
/// branch. One that is put in service tells all the ones it has by then, and they may arrive
/// before <see cref="BranchLaunchedV1"/>.
/// </summary>
/// <param name="Calendar">The country or the division whose calendar lists it, by its code.</param>
/// <param name="Key">Its key in that calendar, the same every year.</param>
/// <param name="Date">The day it is kept.</param>
/// <param name="BranchId">The branch.</param>
/// <param name="Answer"><c>as_usual</c>, <c>closed</c> or <c>other_hours</c>.</param>
[Event("branches.holiday.answered")]
public sealed record HolidayAnsweredV1(string Calendar, string Key, DateOnly Date, Guid BranchId, string Answer)
    : IIntegrationEvent;
