using Frappe.Audit.Domain.Inspections;

namespace Frappe.Audit.Application.Ports;

internal interface IInspectionRepository
{
    void Add(Inspection inspection);
}
