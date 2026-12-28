using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.LookUpInvitation;

internal sealed class LookUpInvitationHandler(
    IInvitationLinks links,
    IInvitationReader invitations,
    IIdentityFacade identity,
    ICurrentLocale current,
    TimeProvider time
) : IQueryHandler<LookUpInvitation, Result<InvitationDetails>>
{
    public async ValueTask<Result<InvitationDetails>> Handle(
        LookUpInvitation query,
        CancellationToken cancellationToken
    )
    {
        if (await invitations.FindGoodAsync(links, query.Token, time.GetUtcNow(), cancellationToken) is not { } found)
            return OwnerInvitationErrors.NotFound;

        var invitation = found.Invitation;
        var inviter = await identity.ListPeopleAsync([invitation.InvitedBy.Value], cancellationToken);
        if (inviter.IsFailure)
            return inviter.Error;

        // They proved the address is theirs: they have the link that was sent to it.
        var hasAccount = await identity.HasAccountAsync(invitation.Email.Value, cancellationToken);
        if (hasAccount.IsFailure)
            return hasAccount.Error;

        return new InvitationDetails(
            invitation.Id.Value,
            found.Told(current),
            inviter.Value.Select(PersonName.Of).FirstOrDefault(),
            invitation.Email.Value,
            invitation.ExpiresAt,
            NeedsAccount: !hasAccount.Value
        );
    }
}
