using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Persistence.Migrations;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// Brings the store of the audit to what <see cref="AuditSchema"/> says, and then asks the database whether it is so,
/// whoever gave a right or a policy.
/// </summary>
[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "DDL takes no parameters. Every name is a constant of the audit or a quoted role of the Migrator's configuration."
)]
internal static class AuditMigrator
{
    // Every right that is not one of these is one too many, on the tables and on each of their partitions. A role has the
    // rights of every role it is a member of: at once, or one SET ROLE away.
    private const string ExcessSql = """
        WITH store AS (
            SELECT tree.relid, tree.level
            FROM unnest($3::text[]) AS parent, pg_partition_tree(('platform.' || parent)::regclass) AS tree
        ),
        acting AS (
            SELECT who, role.oid AS role FROM unnest(ARRAY[$1, $2]) AS who, pg_roles AS role WHERE pg_has_role(who, role.oid, 'MEMBER')
        )
        SELECT DISTINCT relid::regclass::text || ' can be changed by ' || who
        FROM store, acting
        WHERE has_table_privilege(role, relid, 'UPDATE, DELETE, TRUNCATE, REFERENCES, TRIGGER, MAINTAIN')
           OR has_any_column_privilege(role, relid, 'UPDATE, REFERENCES')
           OR (who = $2 AND (has_table_privilege(role, relid, 'INSERT') OR has_any_column_privilege(role, relid, 'INSERT')))
        UNION
        SELECT relid::regclass::text || ' can be reached by ' || who || ' around the policies'
        FROM store, acting
        WHERE level > 0
          AND (has_table_privilege(role, relid, 'SELECT, INSERT') OR has_any_column_privilege(role, relid, 'SELECT, INSERT'))
        UNION
        SELECT 'platform.' || name || ' can be run by ' || $1
        FROM unnest($4::text[]) AS name, acting
        WHERE who = $1 AND has_function_privilege(role, 'platform.' || name, 'EXECUTE')
        UNION
        SELECT proof || ' can be reached by ' || $1
        FROM acting, unnest($5::text[]) AS proof
        WHERE who = $1 AND (
            has_table_privilege(role, proof, 'SELECT, INSERT, UPDATE, DELETE, TRUNCATE, REFERENCES, TRIGGER, MAINTAIN')
            OR has_any_column_privilege(role, proof, 'SELECT, INSERT, UPDATE, REFERENCES')
        )
        UNION
        SELECT proof || ' can be changed by ' || $2
        FROM acting, unnest($5::text[]) AS proof
        WHERE who = $2 AND (
            has_table_privilege(role, proof, 'UPDATE, DELETE, TRUNCATE, REFERENCES, TRIGGER, MAINTAIN')
            OR has_any_column_privilege(role, proof, 'UPDATE, REFERENCES')
        )
        UNION
        SELECT $1 || ' can act as ' || $2 WHERE pg_has_role($1, $2, 'MEMBER')
        """;

    private const string PoliciesSql = """
        SELECT concat_ws('|', policy.polname, policy.polcmd, policy.polpermissive, policy.polroles::regrole[]::text,
                         pg_get_expr(policy.polqual, policy.polrelid), pg_get_expr(policy.polwithcheck, policy.polrelid))
        FROM pg_policy AS policy JOIN pg_class AS relation ON relation.oid = policy.polrelid
        WHERE policy.polrelid = $1::regclass AND relation.relrowsecurity
        ORDER BY 1
        """;

    public static async Task ApplyAsync(
        NpgsqlConnection connection,
        string runtimeRole,
        string auditorRole,
        CancellationToken cancellationToken
    )
    {
        var (runtime, auditor) = (Quote(runtimeRole), Quote(auditorRole));
        // One command, so one transaction: PostgreSQL lets everybody run a function that is new, and whatever stops the Migrator
        // half way, nobody is left with one that runs as the owner.
        await ExecuteAsync(
            connection,
            $"{AuditSchema.Statements()}\n{RightsToRun(runtime, auditor)}",
            cancellationToken
        );
        foreach (var table in AuditSchema.Tables)
            await ProtectAsync(connection, table, runtime, auditor, cancellationToken);

        await ExecuteAsync(
            connection,
            $"""
            REVOKE ALL ON {PlatformSchema.Name}.{AuditSchema.Seals} FROM PUBLIC, {runtime}, {auditor};
            GRANT SELECT, INSERT ON {PlatformSchema.Name}.{AuditSchema.Seals} TO {auditor};
            REVOKE ALL ON {PlatformSchema.Name}.{AuditSchema.Ended} FROM PUBLIC, {runtime}, {auditor};
            GRANT SELECT ON {PlatformSchema.Name}.{AuditSchema.Ended} TO {auditor};
            """,
            cancellationToken
        );

        await ExecuteAsync(
            connection,
            $"""
            GRANT USAGE ON SCHEMA {PlatformSchema.Name} TO {auditor};
            SELECT {PlatformSchema.Name}.audit_add_periods({AuditSchema.MonthsAhead});
            """,
            cancellationToken
        );
        await EnsureNothingElseIsAllowedAsync(connection, runtimeRole, auditorRole, cancellationToken);
        await EnsurePoliciesAreOursAsync(connection, runtime, auditor, cancellationToken);
    }

    /// <summary>The tables of the audit with every partition of them, which no other check of the schema may judge.</summary>
    public static async Task<IReadOnlyList<string>> TablesAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken
    ) =>
        [
            AuditSchema.Seals,
            AuditSchema.Ended,
            .. await ReadAsync(
                connection,
                """
                SELECT relation.relname::text FROM unnest($1::text[]) AS parent,
                     pg_partition_tree(('platform.' || parent)::regclass) AS tree JOIN pg_class AS relation ON relation.oid = tree.relid
                """,
                cancellationToken,
                // One value that is an array, and not an array of values.
                (object)AuditSchema.Tables.ToArray()
            ),
        ];

    /// <summary>The auditor runs every function but the one the others use to take the tables: nobody calls it but the owner.</summary>
    private static string RightsToRun(string runtime, string auditor) =>
        string.Join(
            '\n',
            AuditSchema
                .Functions.Select(function => $"""
                    REVOKE ALL ON FUNCTION {PlatformSchema.Name}.{function} FROM PUBLIC, {runtime};
                    GRANT EXECUTE ON FUNCTION {PlatformSchema.Name}.{function} TO {auditor};
                    """
                )
                .Append(
                    $"REVOKE ALL ON FUNCTION {PlatformSchema.Name}.audit_take_all() FROM PUBLIC, {runtime}, {auditor};"
                )
        );

    /// <summary>A table that is protected already is left alone: what turns it on locks every query out.</summary>
    private static async Task ProtectAsync(
        NpgsqlConnection connection,
        string table,
        string runtime,
        string auditor,
        CancellationToken cancellationToken
    )
    {
        var name = $"{PlatformSchema.Name}.{table}";
        // Not forced: the functions run as the owner, and they are the only way past the policies.
        var policies = AuditSchema
            .Policies.Where(policy => string.Equals(policy.Table, table, StringComparison.Ordinal))
            .Select(policy => $"""
                IF NOT EXISTS (SELECT 1 FROM pg_policy WHERE polrelid = '{name}'::regclass AND polname = '{policy.Name}') THEN
                    {policy.CreateOn(name, policy.Name, policy.IsOfAuditor ? auditor : runtime)};
                END IF;
                """
            );
        await ExecuteAsync(
            connection,
            $"""
            DO $$
            BEGIN
                IF NOT (SELECT relrowsecurity FROM pg_class WHERE oid = '{name}'::regclass) THEN
                    ALTER TABLE {name} ENABLE ROW LEVEL SECURITY;
                END IF;
                {string.Join('\n', policies)}
            END;
            $$;
            REVOKE ALL ON {name} FROM {runtime}, {auditor}, PUBLIC;
            GRANT SELECT, INSERT ON {name} TO {runtime};
            GRANT SELECT ON {name} TO {auditor};
            """,
            cancellationToken
        );
    }

    private static async Task EnsureNothingElseIsAllowedAsync(
        NpgsqlConnection connection,
        string runtimeRole,
        string auditorRole,
        CancellationToken cancellationToken
    )
    {
        var excess = await ReadAsync(
            connection,
            ExcessSql,
            cancellationToken,
            runtimeRole,
            auditorRole,
            AuditSchema.Tables.ToArray(),
            AuditSchema.Functions.ToArray(),
            new[] { $"{PlatformSchema.Name}.{AuditSchema.Seals}", $"{PlatformSchema.Name}.{AuditSchema.Ended}" }
        );
        if (excess.Count > 0)
            throw new PolicyCoverageException($"The audit allows more than it says: {string.Join("; ", excess)}.");
    }

    /// <summary>
    /// Policies add up, so one more lets its rows through as well, and one with the right name may say anything. They are
    /// compared with the same ones made on a table of this transaction, which PostgreSQL writes back the same way.
    /// </summary>
    private static async Task EnsurePoliciesAreOursAsync(
        NpgsqlConnection connection,
        string runtime,
        string auditor,
        CancellationToken cancellationToken
    )
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        foreach (var table in AuditSchema.Tables)
        {
            var reference = $"pg_temp.{table}_reference";
            var policies = AuditSchema
                .Policies.Where(policy => string.Equals(policy.Table, table, StringComparison.Ordinal))
                .Select(policy =>
                    policy.CreateOn(reference, policy.Name, policy.IsOfAuditor ? auditor : runtime) + ";"
                );
            await ExecuteAsync(
                connection,
                $"""
                CREATE TEMP TABLE {table}_reference (tenant_id uuid, part text, position xid8) ON COMMIT DROP;
                ALTER TABLE {reference} ENABLE ROW LEVEL SECURITY;
                {string.Join('\n', policies)}
                """,
                cancellationToken
            );
            var expected = await ReadAsync(connection, PoliciesSql, cancellationToken, reference);
            var actual = await ReadAsync(connection, PoliciesSql, cancellationToken, $"{PlatformSchema.Name}.{table}");
            if (!expected.SequenceEqual(actual, StringComparer.Ordinal))
            {
                throw new PolicyCoverageException(
                    $"The policies of {PlatformSchema.Name}.{table} are not exactly the audit's: {string.Join("; ", actual)}."
                );
            }
        }

        await transaction.RollbackAsync(cancellationToken);
    }

    private static async Task<List<string>> ReadAsync(
        NpgsqlConnection connection,
        string sql,
        CancellationToken cancellationToken,
        params object[] values
    )
    {
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var value in values)
            command.Parameters.Add(new NpgsqlParameter { Value = value });

        List<string> rows = [];
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            rows.Add(reader.GetString(0));

        return rows;
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
