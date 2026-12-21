using Frappe.Identity.Domain.Registrations;

namespace Frappe.Identity.Application.Ports;

internal interface IRegistrationRepository
{
    Task<Registration?> GetAsync(RegistrationId id, CancellationToken cancellationToken);

    void Add(Registration registration);
}
