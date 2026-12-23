using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Entries.ListAuditEntries;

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
        var seesAccess = await caller.HoldAsync(EntryPermissions.ViewAccess, cancellationToken);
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

        var entries = await presenter.PresentAsync(page.Value.Entries, cancellationToken);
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
