using Frappe.Businesses.Domain.Profiles;

namespace Frappe.Businesses.Application.Ports;

internal interface IProfileRepository
{
    void Add(Profile profile);
}
