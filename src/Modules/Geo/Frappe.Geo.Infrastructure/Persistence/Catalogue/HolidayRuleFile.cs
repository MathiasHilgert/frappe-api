namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>A rule of a holidays file.</summary>
internal sealed record HolidayRuleFile(
    string Key,
    Dictionary<string, string> Name,
    string Category,
    string? Community,
    RuleDateFile Date,
    string? Move,
    IReadOnlyList<string>? Matches,
    string? Division,
    HolidaySourceFile? Source
);
