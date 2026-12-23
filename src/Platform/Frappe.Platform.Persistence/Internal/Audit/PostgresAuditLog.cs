using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Persistence.Internal.Personal;
using Frappe.Platform.Primitives;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>The audit as the tenant of the unit of work reads it, in its transaction.</summary>
internal sealed class PostgresAuditLog(
    UnitOfWorkConnection unitOfWork,
    AuditLogReader reader,
    PersonalDataProtector protector,
    ICurrentPrincipal principal,
    TimeProvider time
) : IAuditLog
{
    private NpgsqlTransaction Transaction =>
        unitOfWork.Transaction ?? throw new InvalidOperationException("The audit is read in a unit of work.");

    public async Task<Result<AuditLogPage>> ListAsync(
        AuditLogFilter filter,
        int limit,
        string? cursor,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(filter);
        var now = time.GetUtcNow();
        AuditCursor? last = null;
        if (cursor is not null)
        {
            last = AuditCursor.Open(cursor, Tenant(), principal.Actor.Reference, filter, protector);
            if (last is null)
            {
                return Error.Validation([
                    new("cursor", PagingErrors.InvalidCursorCode, "cursor is not one this list returned."),
                ]);
            }
        }

        var followsAnother = last?.IsOfOneReading(now) ?? false;
        var fetched = await reader.ListAsync(
            unitOfWork.Connection,
            Transaction,
            filter,
            last?.After,
            limit + 1,
            cancellationToken
        );
        if (fetched.Count <= limit)
            return new AuditLogPage(fetched, NextCursor: null, followsAnother);

        AuditLogEntry[] page = [.. fetched.Take(limit)];
        AuditCursor next = new(new(page[^1].OccurredAt, page[^1].Id), followsAnother ? last!.Since : now);
        return new AuditLogPage(
            page,
            next.Close(Tenant(), principal.Actor.Reference, filter, protector),
            followsAnother
        );
    }

    public Task<AuditLogEntry?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        reader.FindAsync(unitOfWork.Connection, Transaction, id, cancellationToken);

    private TenantId Tenant() =>
        principal.TenantId ?? throw new InvalidOperationException("The audit is read in the tenant of a unit of work.");
}
