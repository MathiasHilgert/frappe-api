using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Invitations.ListMyInvitations;

/// <summary>An invitation that waits, with the little that is told of its business to whoever is not inside.</summary>
internal sealed record WaitingInvitation(
    Guid Id,
    Guid BusinessId,
    string Name,
    string MainType,
    LocalizedText TypeName,
    Uri? LogoUrl,
    DateTimeOffset ExpiresAt
);
