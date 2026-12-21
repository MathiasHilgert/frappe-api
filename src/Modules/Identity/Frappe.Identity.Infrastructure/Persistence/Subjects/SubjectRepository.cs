using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.Subjects;

internal sealed class SubjectRepository(IdentityDbContext context, IPersonalLookup lookup) : ISubjectRepository
{
    public async Task<Subject?> GetHeldAsync(SubjectId id, CancellationToken cancellationToken)
    {
        // Read after the row is held, so it is what the last one to change it left.
        await context.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM identity.subjects WHERE id = {id.Value} FOR UPDATE",
            cancellationToken
        );
        return await context.Subjects.FirstOrDefaultAsync(subject => subject.Id == id, cancellationToken);
    }

    public Task<KeptPassword?> FindPasswordAsync(Email email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);
        var hash = lookup.HashInNoTenant(email.Value);
        return context
            .Subjects.AsNoTracking()
            .Where(subject =>
                subject.Password != null
                && EF.Property<byte[]>(subject.Account!, PersonalColumns.Lookup(nameof(Account.Email))) == hash
            )
            .Select(subject => new KeptPassword(subject.Id, subject.Password!.Hash, subject.Password.ChangedAt))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<Subject?> FindByEmailAsync(Email email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);
        var hash = lookup.HashInNoTenant(email.Value);
        return context.Subjects.FirstOrDefaultAsync(
            subject => EF.Property<byte[]>(subject.Account!, PersonalColumns.Lookup(nameof(Account.Email))) == hash,
            cancellationToken
        );
    }

    public void Add(Subject subject) => context.Subjects.Add(subject);
}
