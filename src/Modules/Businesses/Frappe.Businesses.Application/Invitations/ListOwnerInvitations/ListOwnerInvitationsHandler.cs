using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.ListOwnerInvitations;

internal sealed class ListOwnerInvitationsHandler(
    IListOwnerInvitationsQueryService invitations,
    ICurrentPrincipal caller,
    TimeProvider time
) : IQueryHandler<ListOwnerInvitations, Result<OpenInvitations>>
{
    public async ValueTask<Result<OpenInvitations>> Handle(
        ListOwnerInvitations query,
        CancellationToken cancellationToken
    )
    {
        if (await invitations.ListAsync(caller.Business(), time.GetUtcNow(), cancellationToken) is not { } waiting)
            return BusinessErrors.NotFound;

        if (waiting.PrimaryOwnerId != caller.Person())
            return OwnerErrors.NotPrimary;

        return new OpenInvitations([
            .. waiting.Invitations.Select(one => new OpenInvitation(one.Id.Value, one.Email.Value, one.ExpiresAt)),
        ]);
    }
}
