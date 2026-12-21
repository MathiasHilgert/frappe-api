using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Sessions;

namespace Frappe.Identity.Infrastructure.Persistence.Sessions;

internal sealed class SessionRepository(IdentityDbContext context) : ISessionRepository
{
    public void Add(Session session) => context.Sessions.Add(session);
}
