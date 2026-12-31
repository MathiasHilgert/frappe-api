using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Holidays.Events;

/// <summary>Somebody said what a branch that works does on a holiday, or changed it.</summary>
[Metric("branches.holiday.answered", Labels = [nameof(Answer)])]
internal sealed record HolidayAnswered(
    Holiday Holiday,
    BranchId BranchId,
    HolidayAnswer Answer,
    DateTimeOffset AnsweredAt
) : IDomainEvent;
