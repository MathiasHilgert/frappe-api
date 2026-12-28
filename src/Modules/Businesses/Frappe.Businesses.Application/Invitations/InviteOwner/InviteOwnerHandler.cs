using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.InviteOwner;

/// <summary>
/// Whether the address is of an owner is asked of the accounts of the owners there are, which they already see. Whether
/// it has an account at all is not asked, so nobody is told.
/// </summary>
internal sealed class InviteOwnerHandler(
    IBusinessRepository businesses,
    IIdentityFacade identity,
    IInvitationAllowance allowance,
    IOncePerRun once,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<InviteOwner, Result<SentInvitation>>
{
    public async ValueTask<Result<SentInvitation>> Handle(InviteOwner command, CancellationToken cancellationToken)
    {
        if (await businesses.HoldAsync(caller.Business(), cancellationToken) is not { } business)
            return BusinessErrors.NotFound;

        var owners = await identity.ListPeopleAsync(
            [.. business.Owners.Select(owner => owner.PersonId.Value)],
            cancellationToken
        );
        if (owners.IsFailure)
            return owners.Error;

        var invited = business.Invite(
            caller.Person(),
            command.Email,
            owners.Value.Any(owner => string.Equals(owner.Email, command.Email.Value, StringComparison.Ordinal)),
            time.GetUtcNow()
        );
        if (invited.IsFailure)
            return invited.Error;

        return await once.TakeAsync(allowance, caller.Person(), command.Email, cancellationToken) is { } wait
            ? OwnerInvitationErrors.TooSoon(wait)
            : new SentInvitation(invited.Value.Id.Value, invited.Value.ExpiresAt);
    }
}
