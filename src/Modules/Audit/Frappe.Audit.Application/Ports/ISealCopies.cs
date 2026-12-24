using Frappe.Platform.Application.Abstractions.Auditing;

namespace Frappe.Audit.Application.Ports;

/// <summary>The copies of the seals outside the database, where whoever changes the database does not come.</summary>
internal interface ISealCopies
{
    /// <summary>Keeps one. Keeping the same one again does no harm.</summary>
    /// <returns>Whether it is there now; not when there is another one with its number.</returns>
    ValueTask<bool> KeepAsync(AuditSeal seal, CancellationToken cancellationToken);

    /// <summary>Reads one; <see langword="null"/> when there is none.</summary>
    ValueTask<AuditSeal?> FindAsync(long run, CancellationToken cancellationToken);
}
