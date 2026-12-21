using Frappe.Widgets.Domain.Technicians;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Ports;

internal interface ITechnicianRepository
{
    Task<Technician?> GetAsync(TechnicianId id, CancellationToken cancellationToken);

    Task<Technician?> FindByEmailAsync(ContactEmail email, CancellationToken cancellationToken);

    void Add(Technician technician);
}
