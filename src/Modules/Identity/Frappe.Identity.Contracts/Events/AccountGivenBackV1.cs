using Frappe.Platform.Contracts;

namespace Frappe.Identity.Contracts.Events;

/// <summary>
/// Whoever runs the platform gave an account back to its owner: somebody else had it. What was done with it between the
/// two moments may not be the owner's. It has no password until its owner chooses one, and no other event says so.
/// </summary>
/// <param name="AccountId">Whose account it is: what the principal of their requests says as its subject.</param>
/// <param name="TakenAt">When its address was changed to that of somebody else.</param>
/// <param name="GivenBackAt">When it was given back. Every session proven before ended.</param>
[Event("identity.account.given_back", IsGlobal = true)]
public sealed record AccountGivenBackV1(Guid AccountId, DateTimeOffset TakenAt, DateTimeOffset GivenBackAt)
    : IIntegrationEvent;
