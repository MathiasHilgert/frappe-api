using Frappe.Audit.Domain.Entries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Entries.GetAuditEntry;

/// <summary>Whoever opens an entry leaves another, which says which one they opened.</summary>
[Permission(EntryPermissions.View)]
[AlsoAsks(EntryPermissions.ViewChanges)]
[AlsoAsks(EntryPermissions.ViewAccess)]
[Audited]
internal sealed record GetAuditEntry(EntryId EntryId) : IQuery<Result<AuditEntryResponse>>;
