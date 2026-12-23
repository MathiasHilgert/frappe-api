using Frappe.Audit.Application.Ports;
using Frappe.Audit.Domain.Inspections;

namespace Frappe.Audit.Infrastructure.Persistence.Inspections;

internal sealed class InspectionRepository(AuditDbContext context) : IInspectionRepository
{
    public void Add(Inspection inspection) => context.Inspections.Add(inspection);
}
