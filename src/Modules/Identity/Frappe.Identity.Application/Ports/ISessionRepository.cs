using Frappe.Identity.Domain.Sessions;

namespace Frappe.Identity.Application.Ports;

internal interface ISessionRepository
{
    void Add(Session session);
}
