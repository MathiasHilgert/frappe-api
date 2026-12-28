using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

/// <summary>Whoever runs the platform stopped it. Its owners only look.</summary>
internal sealed record BusinessSuspended(BusinessId BusinessId, SuspensionReason Reason, DateTimeOffset SuspendedAt)
    : IDomainEvent;
