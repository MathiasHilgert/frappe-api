using Frappe.Platform.Contracts;

namespace Frappe.Geo.Contracts.Events;

/// <summary>A day is no longer a holiday. It is about no business: the event travels with no tenant.</summary>
/// <param name="Key">What tells the holiday from the others of its place, from year to year.</param>
/// <param name="Country">The country.</param>
/// <param name="Division">The division whose calendar it is, or none for a national holiday.</param>
/// <param name="PreviousDate">The day it was kept.</param>
/// <param name="Category">Its category, which says whether the day is off.</param>
/// <param name="IsOfficial">Whether its date comes from the government and not only from the rules of the law.</param>
[Event("geo.holiday.removed", IsGlobal = true)]
public sealed record HolidayRemovedV1(
    string Key,
    string Country,
    string? Division,
    DateOnly PreviousDate,
    string Category,
    bool IsOfficial
) : IIntegrationEvent;
