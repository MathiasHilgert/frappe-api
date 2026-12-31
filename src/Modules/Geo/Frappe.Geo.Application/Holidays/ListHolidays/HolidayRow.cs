using Frappe.Platform.Domain;

namespace Frappe.Geo.Application.Holidays.ListHolidays;

/// <summary>A holiday as stored, with its category, before it is put in a language.</summary>
/// <param name="Key">Its key.</param>
/// <param name="Place">The country or division of its calendar.</param>
/// <param name="Date">The day it is kept.</param>
/// <param name="OriginalDate">The day it commemorates.</param>
/// <param name="Name">Its name.</param>
/// <param name="Category">Its category.</param>
/// <param name="CategoryName">The name of its category.</param>
/// <param name="IsDayOff">Whether the law gives the day off.</param>
/// <param name="IsCommercial">Whether it is a day that people buy, as Mother's Day.</param>
/// <param name="Community">Its community.</param>
/// <param name="CommunityName">The name of its community.</param>
/// <param name="IsProvisional">Whether a decree may still move it.</param>
internal sealed record HolidayRow(
    string Key,
    string Place,
    DateOnly Date,
    DateOnly? OriginalDate,
    LocalizedText Name,
    string Category,
    LocalizedText CategoryName,
    bool IsDayOff,
    bool IsCommercial,
    string? Community,
    LocalizedText? CommunityName,
    bool IsProvisional
);
