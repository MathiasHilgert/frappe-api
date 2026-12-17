using Frappe.Platform.Application.Abstractions.Tenancy;
using Npgsql;
using NpgsqlTypes;

namespace Frappe.Platform.Persistence.Internal.Messaging;

internal static class Sql
{
    /// <summary>A quoted, schema-qualified table name. The schema is a module name from the host's own module list.</summary>
    public static string Table(string schema, string table)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        return $"\"{schema.Replace("\"", "\"\"", StringComparison.Ordinal)}\".\"{table}\"";
    }

    /// <summary>The tenant a platform table holds as data; NULL for work that belongs to no tenant.</summary>
    public static NpgsqlParameter Tenant(TenantId? tenant) =>
        tenant is { } known
            ? new NpgsqlParameter { Value = known.Value, NpgsqlDbType = NpgsqlDbType.Uuid }
            : new NpgsqlParameter { Value = DBNull.Value, NpgsqlDbType = NpgsqlDbType.Uuid };
}
