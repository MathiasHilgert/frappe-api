using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.CancelInvitation;

internal sealed class CancelInvitationHandler(
    IBusinessRepository businesses,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<CancelInvitation, Result>
{
    public async ValueTask<Result> Handle(CancelInvitation command, CancellationToken cancellationToken) =>
        await businesses.HoldAsync(caller.Business(), cancellationToken) is { } business
            ? business.CancelInvitation(command.InvitationId, caller.Person(), time.GetUtcNow())
            : BusinessErrors.NotFound;
}
