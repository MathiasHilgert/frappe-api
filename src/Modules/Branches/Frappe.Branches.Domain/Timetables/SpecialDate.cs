using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Options;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>A day that is not like the others: its plan replaces the whole day.</summary>
/// <param name="Day">The day of work.</param>
/// <param name="Plan">What is open on it.</param>
/// <param name="Reason">Why it is closed, when somebody said it.</param>
internal sealed record SpecialDate(DateOnly Day, [property: Auditable] DayPlan Plan, ClosingReasonCode? Reason = null)
{
    /// <summary>The calendar of the holiday it answers.</summary>
    [Auditable]
    public string? Calendar { get; init; }

    /// <summary>The key of that holiday.</summary>
    [Auditable]
    public string? HolidayKey { get; init; }

    /// <summary>
    /// Whether that holiday is kept another day now, or not in the city of the branch, so somebody looks at this one
    /// again.
    /// </summary>
    public bool NeedsReview { get; init; }

    /// <summary>The holiday it answers. None when somebody just loaded the day.</summary>
    public HolidayName? Answers => Calendar is null || HolidayKey is null ? null : new(Calendar, HolidayKey);
}
