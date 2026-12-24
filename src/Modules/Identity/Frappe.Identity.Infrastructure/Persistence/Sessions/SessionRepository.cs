using System.Linq.Expressions;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Persistence;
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
        await DeleteAsync(session => session.SubjectId == subject && session.Id == id, cancellationToken) > 0;

    public Task RemoveOthersAsync(SubjectId subject, SessionId kept, CancellationToken cancellationToken) =>
        DeleteAsync(session => session.SubjectId == subject && session.Id != kept, cancellationToken);

    public Task RemoveAllAsync(SubjectId subject, CancellationToken cancellationToken) =>
        DeleteAsync(session => session.SubjectId == subject, cancellationToken);

    private Task<int> DeleteAsync(Expression<Func<Session, bool>> which, CancellationToken cancellationToken) =>
        context.DeleteAuditedAsync(
            context.Sessions.Where(which),
            session => session.Id,
            "sessions of one account",
            cancellationToken
        );
}
