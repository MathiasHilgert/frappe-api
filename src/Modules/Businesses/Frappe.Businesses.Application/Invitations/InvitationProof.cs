using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Businesses.Application.Invitations;

/// <summary>Whoever has the link of an invitation reads the address it was sent to, so they register with no code.</summary>
internal sealed class InvitationProof(IInvitationLinks links, IInvitationReader invitations, TimeProvider time)
    : IAddressProof
{
    public async ValueTask<ProvenAddress?> FindAddressAsync(string token, CancellationToken cancellationToken)
    {
        var read = InvitationToken.Create(token);
        if (read.IsFailure)
            return null;

        return await invitations.FindGoodAsync(links, read.Value, time.GetUtcNow(), cancellationToken) is { } found
            ? new(found.Invitation.Id.Value, found.Invitation.Email.Value)
            : null;
    }
}
