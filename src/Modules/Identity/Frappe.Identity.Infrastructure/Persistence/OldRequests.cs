using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Sessions;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence;

#pragma warning disable RS0030 // What is over deletes itself, by age: nobody did it, and nobody will ask who.
internal sealed class OldRequests(IdentityDbContext context) : IOldRequests
{
    /// <summary>
    /// Anybody can ask for a registration or a reset, so there may be many: no transaction deletes more than this of
    /// one table.
    /// </summary>
    private const int Batch = 10_000;

    public async Task DeleteRequestsAsync(DateTimeOffset before, CancellationToken cancellationToken)
    {
        await context
            .Registrations.Where(registration => registration.Code.SentAt < before)
            .OrderBy(registration => registration.Code.SentAt)
            .Take(Batch)
            .ExecuteDeleteAsync(cancellationToken);
        await context
            .PasswordResets.Where(reset => reset.Code.SentAt < before)
            .OrderBy(reset => reset.Code.SentAt)
            .Take(Batch)
            .ExecuteDeleteAsync(cancellationToken);
        await context
            .EmailChanges.Where(change => change.ConfirmedAt == null && change.Code.SentAt < before)
            .OrderBy(change => change.Code.SentAt)
            .Take(Batch)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public Task DeleteEmailChangesAsync(DateTimeOffset before, CancellationToken cancellationToken) =>
        context
            .EmailChanges.Where(change => change.ConfirmedAt < before)
            .OrderBy(change => change.ConfirmedAt)
            .Take(Batch)
            .ExecuteDeleteAsync(cancellationToken);

    // Only people with an account have one, and each request may write when it was last used: an index on that would
    // cost more on every request than reading the table once a day.
    public Task DeleteSessionsAsync(DateTimeOffset before, CancellationToken cancellationToken)
    {
        var (usedAfter, openedAfter) = Session.LiveAt(before);
        return context
            .Sessions.Where(session =>
                session.LastUsedAt < usedAfter
                || session.OpenedAt < openedAfter
                || context
                    .Subjects.AsNoTracking()
                    .Any(owner =>
                        owner.Id == session.SubjectId
                        && owner.SessionsValidFrom > session.ProvenAt
                        && owner.SessionsValidFrom < before
                    )
            )
            .OrderBy(session => session.Id)
            .Take(Batch)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
#pragma warning restore RS0030
