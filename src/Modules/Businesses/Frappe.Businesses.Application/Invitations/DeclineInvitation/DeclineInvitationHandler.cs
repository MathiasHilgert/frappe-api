using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.DeclineInvitation;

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
        if (await invitations.FindAsync(command.InvitationId, cancellationToken) is not { } found)
            return OwnerInvitationErrors.NotFound;

        var address = await invited.AddressAsync(caller.Person(), cancellationToken);
        if (address.IsFailure)
            return address.Error;

        return await businesses.HoldAsync(found.BusinessId, cancellationToken) is { } business
            ? business.Decline(command.InvitationId, address.Value, time.GetUtcNow())
            : OwnerInvitationErrors.NotFound;
    }
}
