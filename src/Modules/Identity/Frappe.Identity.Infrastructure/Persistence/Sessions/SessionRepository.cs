using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.Sessions;

internal sealed class SessionRepository(IdentityDbContext context) : ISessionRepository
{
    public Task<Session?> GetAsync(SessionId id, CancellationToken cancellationToken) =>
        context.Sessions.FirstOrDefaultAsync(session => session.Id == id, cancellationToken);

    public Task<Session?> GetAsync(SubjectId subject, SessionId id, CancellationToken cancellationToken) =>
        context.Sessions.FirstOrDefaultAsync(
            session => session.Id == id && session.SubjectId == subject,
            cancellationToken
        );

    public void Add(Session session) => context.Sessions.Add(session);

    // Deleted where they are: two requests that close the same one at once are not a conflict to anybody.
    public async Task<bool> RemoveAsync(SubjectId subject, SessionId id, CancellationToken cancellationToken) =>
        await context
            .Sessions.Where(session => session.SubjectId == subject && session.Id == id)
            .ExecuteDeleteAsync(cancellationToken) > 0;

    public Task RemoveOthersAsync(SubjectId subject, SessionId kept, CancellationToken cancellationToken) =>
        context
            .Sessions.Where(session => session.SubjectId == subject && session.Id != kept)
            .ExecuteDeleteAsync(cancellationToken);

    public Task RemoveAllAsync(SubjectId subject, CancellationToken cancellationToken) =>
        context.Sessions.Where(session => session.SubjectId == subject).ExecuteDeleteAsync(cancellationToken);
}
