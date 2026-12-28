using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Audit;

internal sealed class PostgresAuditorLog(
    AuditorConnections connections,
    AuditLogReader reader,
    AuditRepetitions repetitions
) : IAuditorLog
{
    public async Task<CursorPage<AuditLogEntry>?> ListAsync(
        TenantId? tenant,
        AuditLogFilter filter,
        Guid? after,
        int take,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(filter);
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        AuditRead read = new(connection, transaction, AuditReach.Of(tenant));
        AuditPlace? place = null;
        if (after is { } id)
        {
            if (await reader.FindAsync(read, id, cancellationToken) is not { } last)
                return null;

            place = new(last.OccurredAt, last.Id);
        }

        var fetched = await reader.ListAsync(read, filter, place, take + 1, cancellationToken);
        return fetched.Count <= take
            ? new(fetched, NextCursor: null)
            : new([.. fetched.Take(take)], fetched[take - 1].Id.ToString("D"));
    }

    public async Task<AuditErasure> EraseAsync(ActorReference actor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        // Of a kind with no ids, such as the platform itself, there is nobody to erase.
        if (actor.Id is not { } id)
            return new(0, IsWhole: true);

        // What waits to be told first: told meanwhile, it is an entry by the time the entries are emptied.
        var isWhole = await repetitions.EraseAsync(actor, cancellationToken);
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = CommandOf(actor.Type, id, connection);
        // Years of entries, and nobody waits for an answer but whoever runs it.
        command.CommandTimeout = 0;
        return new((long)(await command.ExecuteScalarAsync(cancellationToken))!, isWhole);
    }

    private static NpgsqlCommand CommandOf(string type, string id, NpgsqlConnection connection)
    {
        // Written in any other way it names no tenant: what proves the erasure says the id as the entries do.
        if (
            type is ActorReference.TenantType
            && Guid.TryParseExact(id, "D", out var tenant)
            && string.Equals(tenant.ToString("D"), id, StringComparison.Ordinal)
        )
        {
            return new("SELECT platform.audit_erase_tenant($1)", connection)
            {
                Parameters = { new() { Value = tenant } },
            };
        }

        return new("SELECT platform.audit_erase_actor($1, $2)", connection)
        {
            Parameters =
            {
                new() { Value = type },
                new() { Value = id },
            },
        };
    }
}
