using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Holidays.Events;

/// <summary>A holiday is a few days away, and these branches still say nothing.</summary>
[Metric("branches.holiday.reminded")]
internal sealed record HolidayReminded(Holiday Holiday, IReadOnlyList<BranchId> Branches, DateTimeOffset RemindedAt)
    : IDomainEvent;
