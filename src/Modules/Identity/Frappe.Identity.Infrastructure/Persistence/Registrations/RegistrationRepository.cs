using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Registrations;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.Registrations;

internal sealed class RegistrationRepository(IdentityDbContext context) : IRegistrationRepository
{
    public Task<Registration?> GetAsync(RegistrationId id, CancellationToken cancellationToken) =>
        context.Registrations.FirstOrDefaultAsync(registration => registration.Id == id, cancellationToken);

    public void Add(Registration registration) => context.Registrations.Add(registration);
}
