using Frappe.Platform.Contracts;

namespace Frappe.Identity.Contracts.Events;

/// <summary>Somebody proved an address and has an account.</summary>
/// <param name="AccountId">Whose account it is: what the principal of their requests says as its subject.</param>
/// <param name="RegisteredAt">When.</param>
[Event("identity.account.registered", IsGlobal = true)]
public sealed record AccountRegisteredV1(Guid AccountId, DateTimeOffset RegisteredAt) : IIntegrationEvent;
