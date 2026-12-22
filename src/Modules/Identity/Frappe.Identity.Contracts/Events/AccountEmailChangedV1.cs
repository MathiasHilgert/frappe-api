using Frappe.Platform.Contracts;

namespace Frappe.Identity.Contracts.Events;

/// <summary>
/// An account has another address. One that is given back to its owner has the old one again, and says so with this
/// event too.
/// </summary>
/// <param name="AccountId">Whose account it is: what the principal of their requests says as its subject.</param>
/// <param name="ChangedAt">When.</param>
[Event("identity.account.email_changed", IsGlobal = true)]
public sealed record AccountEmailChangedV1(Guid AccountId, DateTimeOffset ChangedAt) : IIntegrationEvent;
