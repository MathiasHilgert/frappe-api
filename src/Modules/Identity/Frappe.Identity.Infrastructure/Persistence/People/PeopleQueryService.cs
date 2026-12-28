using System.Security.Cryptography;
using Frappe.Identity.Application.People;
using Frappe.Identity.Application.Registrations.RegisterInvited;
using Frappe.Identity.Contracts;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Frappe.Identity.Infrastructure.Persistence.People;

/// <summary>
/// Reads only what it answers. A whole subject would also bring the hash of their password and every document they
/// accepted.
/// </summary>
internal sealed partial class PeopleQueryService(
    IdentityDbContext context,
    IPersonalReader personal,
    IPersonalLookup lookup,
    ILogger<PeopleQueryService> logger
) : IPeopleQueryService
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
        return [.. rows.Select(Read).OfType<IdentityPerson>()];
    }

    public Task<Locale?> FindLanguageAsync(Email email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);
        var hash = lookup.HashInNoTenant(email.Value);
        return context
            .Subjects.AsNoTracking()
            .Where(subject =>
                EF.Property<byte[]>(subject.Account!, PersonalColumns.Lookup(nameof(Account.Email))) == hash
            )
            .Select(subject => subject.Account!.Locale)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<AddressUse> FindUseAsync(ProvenEmail proven, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(proven);
        var hash = lookup.HashInNoTenant(proven.Email.Value);
        var accounts = await context
            .Database.SqlQuery<bool>(
                $"""
                SELECT account.email_lookup = {hash} AS "Value" FROM identity.accounts AS account
                WHERE account.email_lookup = {hash}
                   OR account.id = (SELECT subject.id FROM identity.subjects AS subject WHERE subject.link_id = {proven.Link.Value})
                """
            )
            .ToListAsync(cancellationToken);
        if (accounts.Count == 0)
            return AddressUse.None;

        return accounts.Contains(true) ? AddressUse.HasAccount : AddressUse.LinkUsed;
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

    /// <summary>
    /// Somebody that cannot be read, such as one written with a key this replica does not have yet, is left out: the rest
    /// are still named.
    /// </summary>
    private IdentityPerson? Read(Row row)
    {
        try
        {
            return new(
                row.Id,
                Read(row, "given_name", row.GivenName)!,
                Read(row, "family_name", row.FamilyName),
                Read(row, "email", row.Email)!,
                row.Locale
            );
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            Log.UnreadablePerson(logger, exception, row.Id);
            return null;
        }
    }

    private string? Read(Row row, string column, string? stored) =>
        personal.ReadInNoTenant(Accounts, column, row.Id, stored);

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "The account {Subject} cannot be decrypted: whoever asked who they are is not told of them."
        )]
        public static partial void UnreadablePerson(ILogger logger, Exception exception, Guid subject);
    }

    private sealed class Row
    {
        public Guid Id { get; set; }

        public string? GivenName { get; set; }

        public string? FamilyName { get; set; }

        public string? Email { get; set; }

        public string Locale { get; set; } = string.Empty;
    }
}
