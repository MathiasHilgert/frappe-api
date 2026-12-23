using Frappe.Audit.Domain.Seals;

namespace Frappe.Audit.Application.Seals.StartAuditAgain;

/// <summary>How the audit was when somebody started again.</summary>
/// <param name="Number">The seal that covers all there is.</param>
/// <param name="Broken">What did not hold before, and what the seals that were lost say that is not there.</param>
internal sealed record RestartedAudit(SealNumber Number, IReadOnlyList<BrokenSeal> Broken);
