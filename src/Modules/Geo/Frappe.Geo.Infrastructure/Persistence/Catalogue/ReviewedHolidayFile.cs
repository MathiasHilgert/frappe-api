namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>A correction of a holidays file. With no date it removes the holiday of that year.</summary>
internal sealed record ReviewedHolidayFile(
    int Year,
    string Key,
    DateOnly? Date,
    Dictionary<string, string>? Name,
    string? Category,
    string? Division,
    HolidaySourceFile? Source
);
