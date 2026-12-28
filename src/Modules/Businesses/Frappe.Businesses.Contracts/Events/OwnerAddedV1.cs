using Frappe.Platform.Contracts;

namespace Frappe.Businesses.Contracts.Events;

/// <summary>Somebody became an owner: from now on they see and change everything. A fact: every one of them is processed.</summary>
/// <param name="BusinessId">The business, which is the tenant.</param>
/// <param name="PersonId">Their account.</param>
/// <param name="AddedAt">When.</param>
[Event("businesses.owner.added")]
public sealed record OwnerAddedV1(Guid BusinessId, Guid PersonId, DateTimeOffset AddedAt) : IIntegrationEvent;
