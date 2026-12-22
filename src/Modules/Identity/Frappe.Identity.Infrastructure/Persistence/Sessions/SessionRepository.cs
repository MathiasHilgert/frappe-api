using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Sessions;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.Sessions;

internal sealed class SessionRepository(IdentityDbContext context) : ISessionRepository
{
    public Task<Session?> GetAsync(SessionId id, CancellationToken cancellationToken) =>
        context.Sessions.FirstOrDefaultAsync(session => session.Id == id, cancellationToken);

    public void Add(Session session) => context.Sessions.Add(session);
}
