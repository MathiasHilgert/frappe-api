using Frappe.Audit.Domain.Seals;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Seals.VerifyAudit;

/// <summary>Compares the audit with its seals, and each of them with its copy outside.</summary>
/// <param name="From">The first seal. With none, the last ones and a few of the older, taken at random.</param>
/// <param name="To">The last seal; the last there is, when it is not said.</param>
[System]
internal sealed record VerifyAudit(SealNumber? From, SealNumber? To) : ICommand<Result<AuditVerdict>>;
