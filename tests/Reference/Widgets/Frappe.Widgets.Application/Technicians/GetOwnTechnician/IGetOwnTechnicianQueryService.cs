using Frappe.Widgets.Domain.Technicians;

namespace Frappe.Widgets.Application.Technicians.GetOwnTechnician;

internal interface IGetOwnTechnicianQueryService
{
    Task<TechnicianResponse?> GetAsync(TechnicianId id, CancellationToken cancellationToken);
}
