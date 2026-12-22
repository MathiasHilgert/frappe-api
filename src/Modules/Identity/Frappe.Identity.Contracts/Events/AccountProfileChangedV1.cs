using Frappe.Platform.Contracts;

namespace Frappe.Identity.Contracts.Events;

/// <summary>Somebody changed their name or their language.</summary>
/// <param name="AccountId">Whose account it is: what the principal of their requests says as its subject.</param>
/// <param name="ChangedAt">When.</param>
[Event("identity.account.profile_changed", IsGlobal = true)]
public sealed record AccountProfileChangedV1(Guid AccountId, DateTimeOffset ChangedAt) : IIntegrationEvent;
