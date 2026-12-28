using Frappe.Platform.Contracts;

namespace Frappe.Businesses.Contracts.Events;

/// <summary>Whoever runs the platform stopped a business. Its owners only look at it.</summary>
/// <param name="BusinessId">The business, which is the tenant.</param>
/// <param name="SuspendedAt">When.</param>
[Event("businesses.business.suspended")]
public sealed record BusinessSuspendedV1(Guid BusinessId, DateTimeOffset SuspendedAt) : IIntegrationEvent;
