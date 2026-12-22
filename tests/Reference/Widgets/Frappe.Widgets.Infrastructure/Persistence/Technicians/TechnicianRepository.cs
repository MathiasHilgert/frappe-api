using Frappe.Platform.Persistence;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Technicians;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.Infrastructure.Persistence.Technicians;

internal sealed class TechnicianRepository(WidgetsDbContext context, IPersonalLookup lookup) : ITechnicianRepository
{
    public Task<Technician?> GetAsync(TechnicianId id, CancellationToken cancellationToken) =>
        context.Technicians.FirstOrDefaultAsync(technician => technician.Id == id, cancellationToken);

    public Task<Technician?> FindByEmailAsync(ContactEmail email, CancellationToken cancellationToken)
    {
        var hash = lookup.HashInNoTenant(email.Value);
        return context.Technicians.FirstOrDefaultAsync(
            technician => EF.Property<byte[]>(technician, PersonalColumns.Lookup(nameof(Technician.Email))) == hash,
            cancellationToken
        );
    }

    public void Add(Technician technician) => context.Technicians.Add(technician);
}
