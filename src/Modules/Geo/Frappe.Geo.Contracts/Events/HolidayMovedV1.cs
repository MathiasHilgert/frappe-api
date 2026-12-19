using Frappe.Platform.Contracts;

namespace Frappe.Geo.Contracts.Events;

/// <summary>A holiday is kept on another day. It is about no business: the event travels with no tenant.</summary>
/// <param name="Key">What tells the holiday from the others of its place, from year to year.</param>
/// <param name="Country">The country.</param>
/// <param name="Division">The division whose calendar it is, or none for a national holiday.</param>
/// <param name="Date">The day it is kept now.</param>
/// <param name="PreviousDate">The day it was kept before.</param>
/// <param name="Category">Its category, which says whether the day is off.</param>
/// <param name="IsOfficial">Whether its date comes from the government and not only from the rules of the law.</param>
[Event("geo.holiday.moved", IsGlobal = true)]
public sealed record HolidayMovedV1(
    string Key,
    string Country,
    string? Division,
    DateOnly Date,
    DateOnly PreviousDate,
    string Category,
    bool IsOfficial
) : IIntegrationEvent;
