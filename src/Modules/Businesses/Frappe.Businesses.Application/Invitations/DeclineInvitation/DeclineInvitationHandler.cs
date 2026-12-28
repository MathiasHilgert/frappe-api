using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.DeclineInvitation;

/// <summary>Whose it is is asked before the business is held, so nobody makes a business that is not theirs wait.</summary>
internal sealed class DeclineInvitationHandler(
    IBusinessRepository businesses,
    IInvitationReader invitations,
    InvitedCaller invited,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<DeclineInvitation, Result>
{
    public async ValueTask<Result> Handle(DeclineInvitation command, CancellationToken cancellationToken)
    {
        if (
            await invitations.FindAsync(command.InvitationId, cancellationToken) is not { } found
            || !found.WaitsAt(time.GetUtcNow())
        )
        {
            return OwnerInvitationErrors.NotFound;
        }

        var address = await invited.AddressAsync(caller.Person(), cancellationToken);
        if (address.IsFailure)
            return address.Error;

        if (address.Value != found.Invitation.Email)
            return OwnerInvitationErrors.OtherAddress;

        return await businesses.HoldAsync(found.BusinessId, cancellationToken) is { } business
            ? business.Decline(command.InvitationId, address.Value, time.GetUtcNow())
            : OwnerInvitationErrors.NotFound;
    }
}
