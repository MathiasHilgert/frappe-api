using Frappe.Audit.Domain.Retention;
using Frappe.Platform.Application.Abstractions.Auditing;

namespace Frappe.Audit.Application.Seals;

/// <summary>How long each kind is kept, as the platform names them.</summary>
internal static class KeptBranches
{
    /// <summary>What is before this has been kept for long enough.</summary>
    public static IReadOnlyDictionary<AuditBranch, DateTimeOffset> Since(
        this RetentionPolicy policy,
        DateTimeOffset now
    )
    {
        ArgumentNullException.ThrowIfNull(policy);
        return Enum.GetValues<KeptKind>()
            .ToDictionary(kind => (AuditBranch)(int)kind, kind => policy.KeptSince(kind, now));
    }
}
