using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>What may be missing from the audit, so its absence breaks no seal.</summary>
public sealed record AuditAbsences
{
    /// <summary>
    /// What is before this was kept for long enough, by what is kept. It comes from the configuration and from what each seal
    /// signed, and never from a table: whoever can write in the database cannot say that a month was over.
    /// </summary>
    public required IReadOnlyDictionary<AuditBranch, DateTimeOffset> KeptSince { get; init; }

    /// <summary>Whoever was erased, by an erasure that is signed. The ones that were needed are told with the answer.</summary>
    public required IReadOnlySet<ActorReference> Erased { get; init; }
}
