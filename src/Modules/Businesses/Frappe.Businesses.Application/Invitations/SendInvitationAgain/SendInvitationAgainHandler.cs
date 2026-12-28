using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.SendInvitationAgain;

internal sealed class SendInvitationAgainHandler(
    IBusinessRepository businesses,
    IInvitationAllowance allowance,
    IOncePerRun once,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<SendInvitationAgain, Result<SentInvitation>>
{
    public async ValueTask<Result<SentInvitation>> Handle(
        SendInvitationAgain command,
        CancellationToken cancellationToken
    )
    {
        if (await businesses.HoldAsync(caller.Business(), cancellationToken) is not { } business)
            return BusinessErrors.NotFound;

        var sent = business.SendAgain(command.InvitationId, caller.Person(), time.GetUtcNow());
        if (sent.IsFailure)
            return sent.Error;

        return await once.TakeAsync(allowance, caller.Person(), sent.Value.Email, cancellationToken) is { } wait
            ? OwnerInvitationErrors.TooSoon(wait)
            : new SentInvitation(sent.Value.Id.Value, sent.Value.ExpiresAt);
    }
}
