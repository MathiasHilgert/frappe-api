using Frappe.Identity.Domain.Registrations;

namespace Frappe.Identity.Application.Ports;

internal interface IRegistrationRepository
{
    Task<Registration?> GetAsync(RegistrationId id, CancellationToken cancellationToken);

    /// <summary>
    /// The registration, held until the unit of work ends: whoever else gives a code of it, or asks for another, waits
    /// for their turn, and nobody is told to try again for something somebody else did.
    /// </summary>
    Task<Registration?> GetHeldAsync(RegistrationId id, CancellationToken cancellationToken);

    void Add(Registration registration);
}
