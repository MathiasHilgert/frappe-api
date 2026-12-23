using Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.PasswordResets;

internal sealed class PasswordResetRepository(IdentityDbContext context, IPersonalLookup lookup)
    : IPasswordResetRepository
{
    public Task<PasswordReset?> GetAsync(PasswordResetId id, CancellationToken cancellationToken) =>
        context.PasswordResets.FirstOrDefaultAsync(reset => reset.Id == id, cancellationToken);

    public async Task<PasswordReset?> GetHeldAsync(PasswordResetId id, CancellationToken cancellationToken)
    {
        // Read after the row is held, so it is what the last one to change it left.
#pragma warning disable RS0030 // It holds the row and writes nothing.
        await context.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM identity.password_resets WHERE id = {id.Value} FOR UPDATE",
            cancellationToken
        );
#pragma warning restore RS0030
        return await GetAsync(id, cancellationToken);
    }

    // A join, which takes no null for equal to another. A comparison would, and PostgreSQL then reads every account: the
    // time of an address that has none would tell.
    public Task<ResetTarget?> FindTargetAsync(PasswordResetId id, CancellationToken cancellationToken)
    {
        var resetEmail = PersonalColumns.Lookup(nameof(PasswordReset.Email));
        var accountEmail = PersonalColumns.Lookup(nameof(Account.Email));
        return (
            from reset in context.PasswordResets.AsNoTracking()
            where reset.Id == id
            join subject in context.Subjects
                on EF.Property<byte[]>(reset, resetEmail) equals EF.Property<byte[]>(subject.Account!, accountEmail)
                into owners
            from owner in owners.DefaultIfEmpty()
            select new ResetTarget(owner == null ? null : (SubjectId?)owner.Id)
        ).FirstOrDefaultAsync(cancellationToken);
    }

    // Where they are: there may be many, and nobody else writes this of them.
    public Task CloseOthersAsync(
        Email address,
        PasswordResetId used,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(address);
        var hash = lookup.HashInNoTenant(address.Value);
        return context.UpdateAuditedAsync(
            context.PasswordResets.Where(reset =>
                reset.Id != used
                && reset.ClosedAt == null
                && EF.Property<byte[]>(reset, PersonalColumns.Lookup(nameof(PasswordReset.Email))) == hash
            ),
            reset => reset.Id,
            reset => reset.ClosedAt,
            now,
            "resets of one address that were still open",
            cancellationToken
        );
    }

    public void Add(PasswordReset reset) => context.PasswordResets.Add(reset);
}
