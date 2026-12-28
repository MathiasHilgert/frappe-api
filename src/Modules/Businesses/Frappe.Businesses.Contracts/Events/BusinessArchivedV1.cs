using Frappe.Platform.Contracts;

namespace Frappe.Businesses.Contracts.Events;

/// <summary>The days to open a business again ended. Nobody enters it, and what it has is kept.</summary>
/// <param name="BusinessId">The business, which is the tenant.</param>
/// <param name="ArchivedAt">When.</param>
[Event("businesses.business.archived")]
public sealed record BusinessArchivedV1(Guid BusinessId, DateTimeOffset ArchivedAt) : IIntegrationEvent;
