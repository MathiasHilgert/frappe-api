using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Holidays;

/// <summary>A correction a reviewed file makes to one holiday of one year: it moves it, adds it, or removes it.</summary>
/// <param name="Year">The year it corrects.</param>
/// <param name="Key">The holiday it corrects or adds.</param>
/// <param name="Date">The day it is kept; none removes it.</param>
/// <param name="Name">Its name, for a holiday the other sources do not have.</param>
/// <param name="Category">Its category, for a holiday the other sources do not have.</param>
/// <param name="Division">The division whose calendar it corrects; none for the national one.</param>
internal sealed record ReviewedHoliday(
    int Year,
    string Key,
    DateOnly? Date,
    LocalizedText? Name,
    string? Category,
    DivisionCode? Division = null
);
