using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Entries.ListAuditEntries;

[SuppressMessage(
    "Frappe",
    "FRAPPE1020:A delicate read says what it showed",
    Justification = "A list shows many things and is about none of them."
)]
internal sealed class ListAuditEntriesHandler(
    IAuditLog log,
    EntryPresenter presenter,
    ICallerPermissions caller,
    IAuditNote audit
) : IQueryHandler<ListAuditEntries, Result<CursorPage<AuditEntryResponse>>>
{
    public async ValueTask<Result<CursorPage<AuditEntryResponse>>> Handle(
        ListAuditEntries query,
        CancellationToken cancellationToken
    )
    {
        var seesAccess = caller.Hold(EntryPermissions.ViewAccess);
        if (query.Filter.IsOfAccess && !seesAccess)
            return EntryErrors.AccessNotAllowed;

        var page = await log.ListAsync(
            FilterOf(query.Filter, seesAccess),
            query.Limit,
            query.Cursor,
            cancellationToken
        );
        if (page.IsFailure)
            return page.Error;

        if (page.Value.FollowsAnother)
            audit.FollowsARead();

        var entries = presenter.Present(page.Value.Entries);
        return new CursorPage<AuditEntryResponse>(entries, page.Value.NextCursor);
    }

    private static AuditEntryKind[] KindsOf(EntryFilter filter, bool seesAccess)
    {
        if (filter.Kind is { } kind)
            return [kind];

        return seesAccess ? Enum.GetValues<AuditEntryKind>() : [AuditEntryKind.Change];
    }

    private static AuditLogFilter FilterOf(EntryFilter filter, bool seesAccess) =>
        new()
        {
            Kinds = KindsOf(filter, seesAccess),
            From = filter.From,
            To = filter.To,
            ActorType = filter.ActorType,
            ActorId = filter.ActorId,
            TargetType = filter.TargetType,
            TargetId = filter.TargetId,
            Action = filter.Action,
            Result = filter.Result,
            OperationId = filter.OperationId,
        };
}
