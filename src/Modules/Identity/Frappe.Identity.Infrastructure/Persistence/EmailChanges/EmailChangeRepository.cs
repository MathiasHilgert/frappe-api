using System.Linq.Expressions;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.EmailChanges;

internal sealed class EmailChangeRepository(IdentityDbContext context, IPersonalLookup lookup) : IEmailChangeRepository
{
    public Task<EmailChange?> GetAsync(EmailChangeId id, CancellationToken cancellationToken) =>
        context.EmailChanges.FirstOrDefaultAsync(change => change.Id == id, cancellationToken);

    public Task<EmailChange?> GetAsync(SubjectId subject, EmailChangeId id, CancellationToken cancellationToken) =>
        context.EmailChanges.FirstOrDefaultAsync(
            change => change.Id == id && change.SubjectId == subject,
            cancellationToken
        );

    public async Task<EmailChange?> GetHeldAsync(
        SubjectId subject,
        EmailChangeId id,
        CancellationToken cancellationToken
    )
    {
        // Read after the row is held, so it is what the last one to change it left.
#pragma warning disable RS0030 // It holds the row and writes nothing.
        await context.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM identity.email_changes WHERE id = {id.Value} AND subject_id = {subject.Value} FOR UPDATE",
            cancellationToken
        );
#pragma warning restore RS0030
        return await GetAsync(subject, id, cancellationToken);
    }

    public Task<EmailChange?> FindByPreviousAsync(
        Email previous,
        DateTimeOffset after,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(previous);
        var hash = lookup.HashInNoTenant(previous.Value);
        return context
            .EmailChanges.Where(change =>
                change.ConfirmedAt > after
                && EF.Property<byte[]>(change, PersonalColumns.Lookup(nameof(EmailChange.PreviousEmail))) == hash
            )
            .OrderByDescending(change => change.ConfirmedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(EmailChange change) => context.EmailChanges.Add(change);

    public Task RemovePendingAsync(SubjectId subject, EmailChangeId kept, CancellationToken cancellationToken) =>
        DeleteAsync(
            change => change.SubjectId == subject && change.Id != kept && change.ConfirmedAt == null,
            cancellationToken
        );

    public Task RemovePendingAsync(SubjectId subject, CancellationToken cancellationToken) =>
        DeleteAsync(change => change.SubjectId == subject && change.ConfirmedAt == null, cancellationToken);

    private Task<int> DeleteAsync(Expression<Func<EmailChange, bool>> which, CancellationToken cancellationToken) =>
        context.DeleteAuditedAsync(
            context.EmailChanges.Where(which),
            change => change.Id,
            "changes of address nobody confirmed",
            cancellationToken
        );
}
