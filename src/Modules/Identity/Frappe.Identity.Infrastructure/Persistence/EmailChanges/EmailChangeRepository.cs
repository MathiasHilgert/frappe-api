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
        context
            .EmailChanges.Where(change =>
                change.SubjectId == subject && change.Id != kept && change.ConfirmedAt == null
            )
            .ExecuteDeleteAsync(cancellationToken);
}
