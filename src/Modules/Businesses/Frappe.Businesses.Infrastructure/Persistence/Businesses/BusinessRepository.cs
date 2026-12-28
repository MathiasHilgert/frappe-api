using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Infrastructure.Persistence.Businesses;

internal sealed class BusinessRepository(BusinessesDbContext context) : IBusinessRepository
{
    public void Add(Business business) => context.Businesses.Add(business);
}
