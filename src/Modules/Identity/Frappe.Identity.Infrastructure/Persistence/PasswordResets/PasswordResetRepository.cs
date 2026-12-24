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
