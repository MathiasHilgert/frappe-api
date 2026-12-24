using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Registrations;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.Registrations;

internal sealed class RegistrationRepository(IdentityDbContext context) : IRegistrationRepository
{
    public Task<Registration?> GetAsync(RegistrationId id, CancellationToken cancellationToken) =>
        context.Registrations.FirstOrDefaultAsync(registration => registration.Id == id, cancellationToken);

    public async Task<Registration?> GetHeldAsync(RegistrationId id, CancellationToken cancellationToken)
    {
        // Read after the row is held, so it is what the last one to change it left.
#pragma warning disable RS0030 // It holds the row and writes nothing.
        await context.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM identity.registrations WHERE id = {id.Value} FOR UPDATE",
            cancellationToken
        );
#pragma warning restore RS0030
        return await GetAsync(id, cancellationToken);
    }

    public void Add(Registration registration) => context.Registrations.Add(registration);
}
