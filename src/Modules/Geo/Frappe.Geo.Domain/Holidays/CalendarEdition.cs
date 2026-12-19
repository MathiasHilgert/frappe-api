namespace Frappe.Geo.Domain.Holidays;

/// <summary>What a calendar should hold, from every source together.</summary>
/// <param name="Status">Its most trusted source.</param>
/// <param name="Source">Where it comes from.</param>
/// <param name="SourceVersion">The fingerprint of the official file it comes from, if any.</param>
/// <param name="Holidays">Its holidays, one per key.</param>
/// <param name="IsAccepted">Whether a person accepted it however much it changes.</param>
internal sealed record CalendarEdition(
    CalendarStatus Status,
    string Source,
    string? SourceVersion,
    IReadOnlyList<HolidayDraft> Holidays,
    bool IsAccepted
);
