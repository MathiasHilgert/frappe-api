namespace Frappe.Audit.Application.Seals.VerifyAudit;

/// <summary>How the audit was found.</summary>
/// <param name="Seals">How many seals were read.</param>
/// <param name="Found">How they were found.</param>
/// <param name="Reaches">What was written after this is in no seal yet, and may have been changed.</param>
/// <param name="PublicKey">The key anybody can check them with.</param>
internal sealed record AuditVerdict(int Seals, CheckedSeals Found, DateTimeOffset? Reaches, string PublicKey);
