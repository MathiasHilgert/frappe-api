using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.RefuseLink;

internal sealed class RefuseLinkHandler(
    IInvitationLinks links,
    IInvitationReader invitations,
    IBusinessRepository businesses,
    TimeProvider time
) : ICommandHandler<RefuseLink, Result>
{
    public async ValueTask<Result> Handle(RefuseLink command, CancellationToken cancellationToken)
    {
        if (links.Read(command.Token.Value) is not { } link)
            return OwnerInvitationErrors.NotFound;

        if (await invitations.FindAsync(link.InvitationId, cancellationToken) is not { } found)
            return OwnerInvitationErrors.NotFound;

        return await businesses.HoldAsync(found.BusinessId, cancellationToken) is { } business
            ? business.RefuseLink(link.InvitationId, link.Number, time.GetUtcNow())
            : OwnerInvitationErrors.NotFound;
    }
}
