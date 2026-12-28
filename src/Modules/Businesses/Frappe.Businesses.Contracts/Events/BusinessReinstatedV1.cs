using Frappe.Platform.Contracts;

namespace Frappe.Businesses.Contracts.Events;

/// <summary>The suspension of a business was lifted. It works again, unless it is closed too.</summary>
/// <param name="BusinessId">The business, which is the tenant.</param>
/// <param name="ReinstatedAt">When.</param>
[Event("businesses.business.reinstated")]
public sealed record BusinessReinstatedV1(Guid BusinessId, DateTimeOffset ReinstatedAt) : IIntegrationEvent;
