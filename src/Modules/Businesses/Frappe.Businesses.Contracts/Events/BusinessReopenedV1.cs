using Frappe.Platform.Contracts;

namespace Frappe.Businesses.Contracts.Events;

/// <summary>A business that was closed is open again, as it was.</summary>
/// <param name="BusinessId">The business, which is the tenant.</param>
/// <param name="ReopenedAt">When.</param>
[Event("businesses.business.reopened")]
public sealed record BusinessReopenedV1(Guid BusinessId, DateTimeOffset ReopenedAt) : IIntegrationEvent;
