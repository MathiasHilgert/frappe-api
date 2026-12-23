using Frappe.Audit.Domain.Inspections;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Inspections.InspectTrail;

/// <summary>
/// Whoever runs the platform reads the audit of a tenant, whole and with the addresses. It is a command and not a query: it
/// leaves an inspection behind, which is what that tenant is told.
/// </summary>
[System]
internal sealed record InspectTrail(TrailSearch Search, AuditEntryKind? Kind, AuditEntryResult? Result)
    : ICommand<Result<CursorPage<AuditLogEntry>>>;
