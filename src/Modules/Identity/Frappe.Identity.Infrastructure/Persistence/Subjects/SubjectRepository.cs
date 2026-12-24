using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.Subjects;

internal sealed class SubjectRepository(IdentityDbContext context, IPersonalLookup lookup) : ISubjectRepository
{
    public Task<Subject?> GetAsync(SubjectId id, CancellationToken cancellationToken) =>
        context.Subjects.FirstOrDefaultAsync(subject => subject.Id == id, cancellationToken);

    public async Task<Subject?> GetHeldAsync(SubjectId id, CancellationToken cancellationToken)
    {
        // Read after the row is held, so it is what the last one to change it left.
#pragma warning disable RS0030 // It holds the row and writes nothing.
        await context.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM identity.subjects WHERE id = {id.Value} FOR UPDATE",
            cancellationToken
        );
#pragma warning restore RS0030
        return await context.Subjects.FirstOrDefaultAsync(subject => subject.Id == id, cancellationToken);
    }

    public async Task<Subject?> FindHeldByEmailAsync(Email email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);
#pragma warning disable RS0030 // It holds the row and writes nothing.
        await context.Database.ExecuteSqlAsync(
            $"""
            SELECT 1 FROM identity.subjects AS subject
            JOIN identity.accounts AS account ON account.id = subject.id
            WHERE account.email_lookup = {lookup.HashInNoTenant(email.Value)}
            FOR UPDATE OF subject
            """,
            cancellationToken
        );
#pragma warning restore RS0030
        return await FindByEmailAsync(email, cancellationToken);
    }

    public Task<KeptPassword?> FindPasswordAsync(Email email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);
        var hash = lookup.HashInNoTenant(email.Value);
        return context
            .Subjects.AsNoTracking()
            .Where(subject =>
                EF.Property<byte[]>(subject.Account!, PersonalColumns.Lookup(nameof(Account.Email))) == hash
            )
            .Select(subject => new KeptPassword(
                subject.Id,
                subject.Password!.Hash,
                (DateTimeOffset?)subject.Password.ChangedAt
            ))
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
