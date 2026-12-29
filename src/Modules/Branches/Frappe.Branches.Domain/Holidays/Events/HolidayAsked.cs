using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Holidays.Events;

/// <summary>A holiday is near, and nobody said what these branches do.</summary>
[Metric("branches.holiday.asked")]
internal sealed record HolidayAsked(Holiday Holiday, IReadOnlyList<BranchId> Branches, DateTimeOffset AskedAt)
    : IDomainEvent;
