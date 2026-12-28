using Frappe.Platform.Contracts;

namespace Frappe.Businesses.Contracts.Events;

/// <summary>Somebody was invited to be an owner. It says neither to which address nor whether it has an account. A fact: every one of them is processed.</summary>
/// <param name="BusinessId">The business, which is the tenant.</param>
/// <param name="InvitationId">The invitation.</param>
/// <param name="InvitedBy">The account of whoever invited them.</param>
/// <param name="InvitedAt">When.</param>
/// <param name="ExpiresAt">Until when it may be answered.</param>
[Event("businesses.owner.invited")]
public sealed record OwnerInvitedV1(
    Guid BusinessId,
    Guid InvitationId,
    Guid InvitedBy,
    DateTimeOffset InvitedAt,
    DateTimeOffset ExpiresAt
) : IIntegrationEvent;
