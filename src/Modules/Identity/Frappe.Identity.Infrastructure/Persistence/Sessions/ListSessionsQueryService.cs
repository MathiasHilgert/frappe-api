using Frappe.Identity.Application.Sessions.ListSessions;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions.Paging;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.Sessions;

internal sealed class ListSessionsQueryService(IdentityDbContext context) : IListSessionsQueryService
{
    public async Task<OffsetPage<SessionItem>> ListAsync(
        SubjectId subject,
        SessionId current,
        OffsetRequest page,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(page);
        var (usedAfter, openedAfter) = Session.LiveAt(now);
        var live = context
            .Sessions.AsNoTracking()
            .Where(session =>
                session.SubjectId == subject
                && session.LastUsedAt > usedAfter
                && session.OpenedAt > openedAfter
                && context
                    .Subjects.AsNoTracking()
                    .Any(owner => owner.Id == session.SubjectId && owner.SessionsValidFrom <= session.ProvenAt)
            );
        var total = await live.CountAsync(cancellationToken);

        // Whole rows, because the device is encrypted: it is read back as the entity is made.
        var found = await live.OrderByDescending(session => session.LastUsedAt)
            .ThenByDescending(session => session.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken);
        SessionItem[] items =
        [
            .. found.Select(session => new SessionItem(
                session.Id.Value,
                session.Device?.Value,
                session.Method,
                session.OpenedAt,
                session.LastUsedAt,
                session.Id == current
            )),
        ];
        return OffsetPage.From(items, page, total);
    }
}
