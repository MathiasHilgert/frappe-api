using Frappe.Branches.Domain.Options;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>A day that is not like the others: its plan replaces the whole day.</summary>
/// <param name="Day">The day of work.</param>
/// <param name="Plan">What is open on it.</param>
/// <param name="Reason">Why it is closed, when somebody said it.</param>
internal sealed record SpecialDate(DateOnly Day, [property: Auditable] DayPlan Plan, ClosingReasonCode? Reason = null);
