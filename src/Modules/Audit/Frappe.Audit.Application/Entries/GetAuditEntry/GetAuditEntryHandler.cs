using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Entries.GetAuditEntry;

internal sealed class GetAuditEntryHandler(
    IAuditLog log,
    EntryPresenter presenter,
    ICallerPermissions caller,
    IAuditNote audit
) : IQueryHandler<GetAuditEntry, Result<AuditEntryResponse>>
{
    /// <summary>What the audit calls one of its own entries, in PascalCase: <c>audit.entry</c>.</summary>
    public const string Subject = "Entry";

    public async ValueTask<Result<AuditEntryResponse>> Handle(GetAuditEntry query, CancellationToken cancellationToken)
    {
        var entry = await log.FindAsync(query.EntryId.Value, cancellationToken);
        // One they may not see is answered as one that is not there.
        if (
            entry is null
            || (
                entry.Kind != AuditEntryKind.Change
                && !await caller.HoldAsync(EntryPermissions.ViewAccess, cancellationToken)
            )
        )
            return EntryErrors.NotFound(query.EntryId);

        audit.About(Subject, query.EntryId.Value.ToString("D"));
        var presented = await presenter.PresentAsync([entry], cancellationToken);
        return Result.Of(presented[0]);
    }
}
