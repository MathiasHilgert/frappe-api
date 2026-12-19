namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>A country's <c>holidays/XX.json</c>: its categories, its rules and what a person corrected or accepted.</summary>
internal sealed record HolidaysFile(
    Dictionary<string, string> OfficialTypes,
    Dictionary<string, HolidayCategoryFile> Categories,
    Dictionary<string, Dictionary<string, string>> Communities,
    IReadOnlyList<HolidayRuleFile> Rules,
    IReadOnlyList<ReviewedHolidayFile>? Reviewed,
    IReadOnlyList<AcceptedVersionFile>? Accepted
);
