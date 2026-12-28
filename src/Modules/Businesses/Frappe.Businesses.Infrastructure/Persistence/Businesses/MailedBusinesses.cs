using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Businesses;

internal sealed class MailedBusinesses(BusinessesDbContext context) : IMailedBusinesses
{
    public Task<MailedBusiness?> FindAsync(BusinessId id, CancellationToken cancellationToken) =>
        (
            from business in context.Businesses.AsNoTracking()
            join card in context.Cards.AsNoTracking() on business.Id equals card.BusinessId
            where business.Id == id
            select new MailedBusiness(
                card.Name.Value,
                card.Language,
                new(business.ClosedAt, business.ClosesOn, business.SuspendedAt, business.ArchivedAt, business.ErasedAt),
                business.PrimaryOwnerId,
                OwnershipTransferOffer.Of(business.TransferOfferedTo, business.TransferOfferExpiresAt)
            )
        ).SingleOrDefaultAsync(cancellationToken);
}
