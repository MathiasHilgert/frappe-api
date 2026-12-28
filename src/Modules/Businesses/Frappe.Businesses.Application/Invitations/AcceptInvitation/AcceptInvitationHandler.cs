using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.AcceptInvitation;

internal sealed class AcceptInvitationHandler(
    IBusinessRepository businesses,
    InvitedCaller invited,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<AcceptInvitation, Result>
{
    public async ValueTask<Result> Handle(AcceptInvitation command, CancellationToken cancellationToken)
    {
        if (await businesses.HoldAsync(caller.Business(), cancellationToken) is not { } business)
            return OwnerInvitationErrors.NotFound;

        var address = await invited.AddressAsync(caller.Person(), cancellationToken);
        return address.IsSuccess
            ? business.Accept(command.InvitationId, caller.Person(), address.Value, time.GetUtcNow())
            : address.Error;
    }
}
