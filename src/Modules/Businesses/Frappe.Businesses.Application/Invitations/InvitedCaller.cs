using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Identity.Contracts;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations;

/// <summary>Somebody who is signed in and answers an invitation: their address decides which ones are theirs.</summary>
internal sealed class InvitedCaller(IIdentityFacade identity, IInvitationReader invitations, TimeProvider time)
{
    /// <summary>The address of their account.</summary>
    public async ValueTask<Result<InvitedEmail>> AddressAsync(PersonId person, CancellationToken cancellationToken)
    {
        var people = await identity.ListPeopleAsync([person.Value], cancellationToken);
        if (people.IsFailure)
            return people.Error;

        // Whoever cannot be read has no address to be known by, for as long as that lasts.
        return people.Value is [var account] ? InvitedEmail.Create(account.Email) : OwnerInvitationErrors.NotFound;
    }

    /// <summary>
    /// The business of an invitation, for the platform to work inside of it. It is asked before the work begins, and the
    /// business asks everything again once it is held.
    /// </summary>
    public async ValueTask<Result<Guid>> BusinessOfAsync(
        OwnerInvitationId invitation,
        PersonId person,
        CancellationToken cancellationToken
    )
    {
        if (
            await invitations.FindAsync(invitation, cancellationToken) is not { } found
            || !found.WaitsAt(time.GetUtcNow())
        )
        {
            return OwnerInvitationErrors.NotFound;
        }

        var address = await AddressAsync(person, cancellationToken);
        if (address.IsFailure)
            return address.Error;

        return address.Value == found.Invitation.Email ? found.BusinessId.Value : OwnerInvitationErrors.OtherAddress;
    }
}
