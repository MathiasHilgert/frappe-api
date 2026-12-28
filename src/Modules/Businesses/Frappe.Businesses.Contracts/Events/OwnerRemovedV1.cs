using Frappe.Platform.Contracts;

namespace Frappe.Businesses.Contracts.Events;

/// <summary>Somebody is not an owner any more, because they left or because they were taken out. A fact: every one of them is processed.</summary>
/// <param name="BusinessId">The business, which is the tenant.</param>
/// <param name="PersonId">Their account.</param>
/// <param name="RemovedAt">When.</param>
[Event("businesses.owner.removed")]
public sealed record OwnerRemovedV1(Guid BusinessId, Guid PersonId, DateTimeOffset RemovedAt) : IIntegrationEvent;
