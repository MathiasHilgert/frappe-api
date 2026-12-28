using Frappe.Platform.Contracts;

namespace Frappe.Businesses.Contracts.Events;

/// <summary>What was kept of a business is being deleted, because somebody asked for it. The platform empties the tables of every module that carry a
/// tenant: only whoever keeps something anywhere else has to do anything.</summary>
/// <param name="BusinessId">The business, which is the tenant.</param>
/// <param name="ErasedAt">When.</param>
[Event("businesses.business.erased")]
public sealed record BusinessErasedV1(Guid BusinessId, DateTimeOffset ErasedAt) : IIntegrationEvent;
