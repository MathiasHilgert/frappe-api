using System.Globalization;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence.Internal.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal;

/// <summary>
/// Who changed a global row. Every business reads the row, so the row never names a person; the name goes here, to a
/// table the application only adds to and that whoever runs the platform reads. It is written in the transaction of
/// the change: one is never kept without the other.
/// </summary>
internal static class GlobalChangeLog
{
    public const string Created = "created";
    public const string Changed = "changed";
    public const string Deleted = "deleted";

    private const string Insert = $"""
        INSERT INTO {PlatformSchema.Name}.{PlatformSchema.GlobalChanges}
            (id, changed_at, table_schema, table_name, row_id, change, subject, tenant_id)
        VALUES ($1, $2, $3, $4, $5, $6, $7, $8)
        """;

    /// <summary>The changes a person is about to save to the global aggregates among <paramref name="entries"/>.</summary>
    /// <param name="entries">The entries of the context, before the save completes them.</param>
    /// <param name="changed">The roots that stay and changed, with whatever they own.</param>
    /// <param name="principal">Who the work runs as. Only a person is recorded: the platform has no name to keep.</param>
    public static List<GlobalChange> Of(
        IEnumerable<EntityEntry> entries,
        IEnumerable<EntityEntry> changed,
        ICurrentPrincipal? principal
    )
    {
        if (principal is not { Kind: PrincipalKind.User, SubjectId: { } subject })
            return [];

        var deleted = entries.Where(entry => entry is { Entity: IAggregateRoot, State: EntityState.Deleted });
        return
        [
            .. changed
                .Concat(deleted)
                .Where(root => root.Metadata.GetGlobalAccess() is not null)
                .Select(root => new GlobalChange(
                    root.Metadata.GetSchema()!,
                    root.Metadata.GetTableName()!,
                    RowIdOf(root),
                    root.State switch
                    {
                        EntityState.Added => Created,
                        EntityState.Deleted => Deleted,
                        _ => Changed,
                    },
                    subject,
                    principal.TenantId
                )),
        ];
    }

    public static async ValueTask SaveAsync(
        DbContext context,
        IReadOnlyList<GlobalChange> changes,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        if (changes.Count == 0)
            return;

        await using var batch = Batch(context, changes, now);
        await batch.ExecuteNonQueryAsync(cancellationToken);
    }

    public static void Save(DbContext context, IReadOnlyList<GlobalChange> changes, DateTimeOffset now)
    {
        if (changes.Count == 0)
            return;

        using var batch = Batch(context, changes, now);
        batch.ExecuteNonQuery();
    }

    /// <summary>One round trip, on the connection and in the transaction the save itself uses.</summary>
    private static NpgsqlBatch Batch(DbContext context, IReadOnlyList<GlobalChange> changes, DateTimeOffset now)
    {
        NpgsqlBatch batch = new(
            (NpgsqlConnection)context.Database.GetDbConnection(),
            (NpgsqlTransaction?)context.Database.CurrentTransaction?.GetDbTransaction()
        );
        foreach (var change in changes)
        {
            NpgsqlBatchCommand insert = new(Insert);
            insert.Parameters.Add(new NpgsqlParameter { Value = Guid.CreateVersion7(now) });
            insert.Parameters.Add(new NpgsqlParameter { Value = now });
            insert.Parameters.Add(new NpgsqlParameter { Value = change.Schema });
            insert.Parameters.Add(new NpgsqlParameter { Value = change.Table });
            insert.Parameters.Add(new NpgsqlParameter { Value = change.RowId });
            insert.Parameters.Add(new NpgsqlParameter { Value = change.Change });
            insert.Parameters.Add(new NpgsqlParameter { Value = change.Subject });
            insert.Parameters.Add(Sql.Tenant(change.TenantId));
            batch.BatchCommands.Add(insert);
        }

        return batch;
    }

    /// <summary>The key, by the values the database stores, so whoever reads the record finds the row with it.</summary>
    private static string RowIdOf(EntityEntry root) =>
        string.Join(
            ',',
            root.Metadata.FindPrimaryKey()!
                .Properties.Select(key =>
                {
                    var value = root.Property(key.Name).CurrentValue;
                    var stored = key.GetTypeMapping().Converter?.ConvertToProvider(value) ?? value;
                    return Convert.ToString(stored, CultureInfo.InvariantCulture);
                })
        );
}
