using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>
/// What may be missing from the audit, so its absence breaks no seal. A period that ended is not here: what ends it signs it.
/// </summary>
public sealed record AuditAbsences
{
    /// <summary>
    /// Whoever was erased, by an erasure that is signed, and when: it explains nothing of what they did later. The ones that
    /// were needed are told with the answer.
    /// </summary>
    public required IReadOnlyDictionary<ActorReference, DateTimeOffset> Erased { get; init; }
}
