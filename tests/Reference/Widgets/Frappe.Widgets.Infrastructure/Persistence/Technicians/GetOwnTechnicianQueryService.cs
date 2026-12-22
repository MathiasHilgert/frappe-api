using Frappe.Widgets.Application.Technicians.GetOwnTechnician;
using Frappe.Widgets.Domain.Technicians;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.Infrastructure.Persistence.Technicians;

internal sealed class GetOwnTechnicianQueryService(WidgetsDbContext context) : IGetOwnTechnicianQueryService
{
    public async Task<TechnicianResponse?> GetAsync(TechnicianId id, CancellationToken cancellationToken)
    {
        // Personal data is decrypted as an entity is loaded, so the whole one is.
        var technician = await context
            .Technicians.AsNoTracking()
            .FirstOrDefaultAsync(technician => technician.Id == id, cancellationToken);
        return technician is null
            ? null
            : new(technician.Id.Value, technician.Email?.Value, technician.Backup?.Email?.Value, technician.Version);
    }
}
