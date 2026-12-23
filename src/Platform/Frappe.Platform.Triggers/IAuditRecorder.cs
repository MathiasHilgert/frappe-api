namespace Frappe.Platform.Triggers;

/// <summary>
/// Writes in the audit what no unit of work leaves: it was refused, it failed, or it only read. Each is a transaction of its
/// own. Provided by the persistence capability.
/// </summary>
public interface IAuditRecorder
{
    /// <summary>
    /// Writes it, or counts it when the same was written too many times already. <see langword="false"/> when it could not:
    /// the answer to a delicate read then does not leave, and what was refused stays refused.
    /// </summary>
    ValueTask<bool> RecordAsync(AuditNotice notice, CancellationToken cancellationToken);
}
