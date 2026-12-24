using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Entries.ListAuditEntries;

/// <summary>Reading the audit is in the audit: once for each list, and not for each of its pages.</summary>
[Permission(EntryPermissions.View)]
[AlsoAsks(EntryPermissions.ViewChanges)]
[AlsoAsks(EntryPermissions.ViewAccess)]
[Audited]
internal sealed record ListAuditEntries(EntryFilter Filter, int Limit, string? Cursor)
    : IQuery<Result<CursorPage<AuditEntryResponse>>>;
