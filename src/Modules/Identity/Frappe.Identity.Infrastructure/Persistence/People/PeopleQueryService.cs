using Frappe.Identity.Application.People;
using Frappe.Identity.Contracts;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.People;

/// <summary>
/// Reads only what it answers. A whole subject would also bring the hash of their password and every document they
/// accepted.
/// </summary>
internal sealed class PeopleQueryService(IdentityDbContext context, IPersonalReader personal, IPersonalLookup lookup)
    : IPeopleQueryService
{
    private const string Accounts = "identity.accounts";

    public async Task<IReadOnlyList<IdentityPerson>> ListAsync(
        IReadOnlyList<SubjectId> people,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(people);
        Guid[] ids = [.. people.Select(person => person.Value)];
        var rows = await context
            .Database.SqlQuery<Row>(
                $"SELECT id, given_name, family_name, email, locale FROM identity.accounts WHERE id = ANY({ids})"
            )
            .ToListAsync(cancellationToken);
        return
        [
            .. rows.Select(row => new IdentityPerson(
                row.Id,
                Read(row, "given_name", row.GivenName)!,
                Read(row, "family_name", row.FamilyName),
                Read(row, "email", row.Email)!,
                row.Locale
            )),
        ];
    }

    public Task<bool> HasAccountAsync(Email email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);
        var hash = lookup.HashInNoTenant(email.Value);
        return context
            .Subjects.AsNoTracking()
            .AnyAsync(
                subject => EF.Property<byte[]>(subject.Account!, PersonalColumns.Lookup(nameof(Account.Email))) == hash,
                cancellationToken
            );
    }

    // Support writes a few of these in a year, by hand: an index would cost more than reading them all.
    public async Task<IReadOnlyList<AccountTakeover>> ListTakeoversAsync(
        SubjectId person,
        CancellationToken cancellationToken
    ) =>
        await context
            .AccountRecoveries.AsNoTracking()
            .Where(recovery => recovery.SubjectId == person && recovery.TakenAt != null)
            .OrderByDescending(recovery => recovery.RecoveredAt)
            .Select(recovery => new AccountTakeover(recovery.TakenAt!.Value, recovery.RecoveredAt))
            .ToListAsync(cancellationToken);

    private string? Read(Row row, string column, string? stored) =>
        personal.ReadInNoTenant(Accounts, column, row.Id, stored);

    private sealed class Row
    {
        public Guid Id { get; set; }

        public string? GivenName { get; set; }

        public string? FamilyName { get; set; }

        public string? Email { get; set; }

        public string Locale { get; set; } = string.Empty;
    }
}
