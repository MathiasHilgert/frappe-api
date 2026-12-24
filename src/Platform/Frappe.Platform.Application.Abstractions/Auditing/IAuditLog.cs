using Frappe.Platform.Primitives;

namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>
/// Reads the audit of the tenant of the current work, and of no other. Who may see what of it is for whoever asks to decide:
/// nothing is hidden here but the address, which no tenant reads.
/// </summary>
public interface IAuditLog
{
    /// <summary>
    /// The entries a filter lets through, the newest first. A cursor is good only with the filter and for the person it was
    /// given with; any other is refused as invalid.
    /// </summary>
    Task<Result<AuditLogPage>> ListAsync(
        AuditLogFilter filter,
        int limit,
        string? cursor,
        CancellationToken cancellationToken
    );

    /// <summary>One entry; <see langword="null"/> when the tenant has none with that id.</summary>
    Task<AuditLogEntry?> FindAsync(Guid id, CancellationToken cancellationToken);
}
