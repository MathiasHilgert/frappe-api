using Frappe.Platform.Application.Abstractions.Auditing;

namespace Frappe.Audit.Application.Ports;

/// <summary>What may be missing from the audit.</summary>
internal interface IAbsencesQueryService
{
    Task<AuditAbsences> ReadAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
