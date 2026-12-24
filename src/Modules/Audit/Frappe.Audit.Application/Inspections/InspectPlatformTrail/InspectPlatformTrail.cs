using Frappe.Audit.Domain.Inspections;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Inspections.InspectPlatformTrail;

/// <summary>
/// Whoever runs the platform reads what is of no tenant: accounts, sessions, what they did themselves. Nobody else is to be
/// told, so it is a delicate read and no more.
/// </summary>
[System]
[Audited]
internal sealed record InspectPlatformTrail(TrailSearch Search, AuditEntryKind? Kind, AuditEntryResult? Result)
    : IQuery<Result<CursorPage<AuditLogEntry>>>;
