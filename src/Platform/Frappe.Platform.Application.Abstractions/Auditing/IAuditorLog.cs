using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>
/// The audit for whoever runs the platform: of any tenant, and of none. It reads with a role of its own, whose connection
/// only the Jobs host has, so in any other host it fails.
/// </summary>
public interface IAuditorLog
{
    /// <summary>At most <paramref name="take"/> entries of one tenant, or of none, the newest first.</summary>
    /// <param name="tenant">Whose they are; <see langword="null"/> for what is of no tenant.</param>
    /// <param name="filter">Which ones.</param>
    /// <param name="after">The entry to go on from.</param>
    /// <param name="take">How many.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>
    /// The entries, and the id to go on from when there are more; <see langword="null"/> when the one it was to go on from is
    /// not there.
    /// </returns>
    Task<CursorPage<AuditLogEntry>?> ListAsync(
        TenantId? tenant,
        AuditLogFilter filter,
        Guid? after,
        int take,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Empties what is personal in every entry of an actor: their name, their reasons, and where they were. What they did
    /// stays, with their id. Of a tenant (<see cref="ActorReference.OfTenant"/>) it is all of that of everybody who worked
    /// in it, and what each thing was called and had; who of the platform came in, and why, stays. It commits by itself, and
    /// doing it again does no harm.
    /// </summary>
    Task<AuditErasure> EraseAsync(ActorReference actor, CancellationToken cancellationToken);
}
