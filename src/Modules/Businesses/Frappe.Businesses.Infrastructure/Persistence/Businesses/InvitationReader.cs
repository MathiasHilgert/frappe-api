using Frappe.Businesses.Application.Invitations;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Businesses;

internal sealed class InvitationReader(BusinessesDbContext context) : IInvitationReader
{
    public Task<StoredInvitation?> FindAsync(OwnerInvitationId id, CancellationToken cancellationToken) =>
        (
            from business in context.Businesses.AsNoTracking()
            from invitation in business.Invitations
            where invitation.Id == id
            join card in context.Cards.AsNoTracking() on business.Id equals card.BusinessId
            join type in context.Types.AsNoTracking() on card.MainType equals type.Id
            select new StoredInvitation(
                business.Id,
                new(business.ClosedAt, business.ClosesOn, business.SuspendedAt, business.ArchivedAt, business.ErasedAt),
                card.Name.Value,
                card.Language,
                card.MainType.Value,
                type.Name,
                card.LogoUrl,
                invitation
            )
        ).SingleOrDefaultAsync(cancellationToken);
}
