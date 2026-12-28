using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Ports;

internal interface IBusinessRepository
{
    void Add(Business business);
}
