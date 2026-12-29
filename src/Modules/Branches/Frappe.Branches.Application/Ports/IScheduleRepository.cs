using Frappe.Branches.Domain.Schedules;

namespace Frappe.Branches.Application.Ports;

internal interface IScheduleRepository
{
    void Add(Schedule schedule);
}
