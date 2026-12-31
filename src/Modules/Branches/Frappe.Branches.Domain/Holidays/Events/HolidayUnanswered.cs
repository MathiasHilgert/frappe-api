using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Holidays.Events;

/// <summary>What a branch that works said of a holiday counts no more: somebody changed its day, and nobody said anything else yet.</summary>
internal sealed record HolidayUnanswered(Holiday Holiday, BranchId BranchId, DateTimeOffset ChangedAt) : IDomainEvent;
