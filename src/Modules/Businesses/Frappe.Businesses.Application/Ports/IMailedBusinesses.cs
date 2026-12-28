using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Ports;

/// <summary>Reads what a mail says of a business.</summary>
internal interface IMailedBusinesses
{
    Task<MailedBusiness?> FindAsync(BusinessId id, CancellationToken cancellationToken);
}
