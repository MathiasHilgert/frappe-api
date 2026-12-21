using Frappe.Identity.Domain.Sessions;

namespace Frappe.Identity.Application.Ports;

internal interface ISessionRepository
{
    Task<Session?> GetAsync(SessionId id, CancellationToken cancellationToken);

    void Add(Session session);
}
