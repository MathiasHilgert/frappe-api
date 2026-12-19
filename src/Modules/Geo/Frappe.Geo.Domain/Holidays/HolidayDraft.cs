using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Holidays;

/// <summary>A holiday as a source says it is, before it is compared with what the calendar holds.</summary>
/// <param name="Key">What tells this holiday from the others of its calendar, from year to year.</param>
/// <param name="Date">The day it is kept.</param>
/// <param name="OriginalDate">The day it commemorates, when it is kept on another.</param>
/// <param name="Name">Its name.</param>
/// <param name="Category">Its category, which says whether the day is off.</param>
/// <param name="Community">The community it applies to, when it applies to one.</param>
/// <param name="CommunityName">The name of that community.</param>
/// <param name="IsProvisional">Whether a decree may still move it.</param>
internal sealed record HolidayDraft(
    string Key,
    DateOnly Date,
    DateOnly? OriginalDate,
    LocalizedText Name,
    string Category,
    string? Community,
    LocalizedText? CommunityName,
    bool IsProvisional
);
