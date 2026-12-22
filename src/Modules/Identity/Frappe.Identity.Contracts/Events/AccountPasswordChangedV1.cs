using Frappe.Platform.Contracts;

namespace Frappe.Identity.Contracts.Events;

/// <summary>An account has another password. Every session proven before that moment ended.</summary>
/// <param name="AccountId">Whose account it is: what the principal of their requests says as its subject.</param>
/// <param name="ChangedAt">When.</param>
[Event("identity.account.password_changed", IsGlobal = true)]
public sealed record AccountPasswordChangedV1(Guid AccountId, DateTimeOffset ChangedAt) : IIntegrationEvent;
