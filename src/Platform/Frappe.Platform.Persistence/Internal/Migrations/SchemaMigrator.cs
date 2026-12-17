using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Persistence.Internal.Messaging;
using Frappe.Platform.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Migrations;

internal sealed partial class SchemaMigrator(
    IEnumerable<ModuleDbContextRegistration> modules,
    IServiceScopeFactory scopes,
    IOptions<MigratorOptions> options,
    ILogger<SchemaMigrator> logger
) : ISchemaMigrator
{
    private const string UnprotectedTablesSql = """
        SELECT c.relname
        FROM pg_class c
        JOIN pg_namespace n ON n.oid = c.relnamespace
        WHERE n.nspname = $1
          AND c.relkind IN ('r', 'p')
          AND NOT (c.relname = ANY($2))
          AND NOT (
            c.relrowsecurity
            AND c.relforcerowsecurity
            -- Permissive policies add up: one more, whatever its name, lets its rows through as well.
            AND (
              SELECT count(*) = 1 AND bool_and(
                p.polcmd = '*'
                AND p.polroles = ARRAY[0::oid]
                AND pg_get_expr(p.polqual, p.polrelid) = $3
                AND pg_get_expr(p.polwithcheck, p.polrelid) = $3
              )
              FROM pg_policy p WHERE p.polrelid = c.oid AND p.polpermissive
            )
            AND EXISTS (
              SELECT 1 FROM pg_attribute a
              WHERE a.attrelid = c.oid AND a.attname = 'tenant_id' AND NOT a.attisdropped
            )
          )
        ORDER BY c.relname
        """;

    public async Task MigrateAsync(CancellationToken cancellationToken)
    {
        // One trace per run: every statement the migrator executes is a span under it.
        using var activity = PersistenceTelemetry.Source.StartActivity("migrate");
        var settings = options.Value;
        // DDL that cannot get its lock gives up instead of holding the whole table's traffic behind it. It is part of
        // the address, so the connections EF Core opens to run the migrations have it too.
        var address = new NpgsqlConnectionStringBuilder(settings.ConnectionString)
        {
            Options = $"-c lock_timeout={(long)settings.LockTimeout.TotalMilliseconds}",
        }.ConnectionString;
        await using var dataSource = NpgsqlDataSource.Create(address);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await EnsureRuntimeRoleIsRestrictedAsync(connection, settings.RuntimeRole, cancellationToken);

        await MigratePlatformAsync(connection, settings.RuntimeRole, cancellationToken);

        foreach (var module in modules)
        {
            var schema = module.Module;
            await ExecuteAsync(connection, $"CREATE SCHEMA IF NOT EXISTS {Quote(schema)}", cancellationToken);

            await using var context = ModuleDbContextFactory.Create(module.Context, schema, address);
#pragma warning disable RS0030 // The Migrator is the one host that migrates.
            await context.Database.MigrateAsync(cancellationToken);
#pragma warning restore RS0030

            var tables = TenantTables(context);
            foreach (var table in tables)
                await ProtectAsync(connection, schema, table, settings.RuntimeRole, cancellationToken);

            // The outbox and inbox are read across tenants by the relay and the consumers: granted, not protected.
            foreach (var table in MessagingTables.All)
                await GrantAsync(connection, schema, table, settings.RuntimeRole, cancellationToken);

            await ExecuteAsync(
                connection,
                $"GRANT USAGE ON SCHEMA {Quote(schema)} TO {Quote(settings.RuntimeRole)}",
                cancellationToken
            );
            await EnsureEveryTableIsProtectedAsync(
                connection,
                schema,
                RowLevelSecurity.ExemptTables,
                cancellationToken
            );
            Log.Migrated(logger, schema, tables.Count);
        }

        await SyncPermissionsAsync(cancellationToken);
    }

    private static async Task MigratePlatformAsync(
        NpgsqlConnection connection,
        string runtimeRole,
        CancellationToken cancellationToken
    )
    {
        foreach (var statement in PlatformSchema.Statements)
            await ExecuteAsync(connection, statement, cancellationToken);

        foreach (var table in PlatformSchema.TenantTables)
            await ProtectAsync(connection, PlatformSchema.Name, table, runtimeRole, cancellationToken);

        foreach (var table in PlatformSchema.ExemptTables)
            await GrantAsync(connection, PlatformSchema.Name, table, runtimeRole, cancellationToken);

        await ExecuteAsync(
            connection,
            $"GRANT USAGE ON SCHEMA {Quote(PlatformSchema.Name)} TO {Quote(runtimeRole)}",
            cancellationToken
        );
        await EnsureEveryTableIsProtectedAsync(
            connection,
            PlatformSchema.Name,
            PlatformSchema.ExemptTables,
            cancellationToken
        );
    }

    private static Task GrantAsync(
        NpgsqlConnection connection,
        string schema,
        string table,
        string runtimeRole,
        CancellationToken cancellationToken
    ) =>
        ExecuteAsync(
            connection,
            $"GRANT SELECT, INSERT, UPDATE, DELETE ON {Quote(schema)}.{Quote(table)} TO {Quote(runtimeRole)}",
            cancellationToken
        );

    private static List<string> TenantTables(ModuleDbContext context) =>
        [
            .. context
                .Model.GetEntityTypes()
                .Where(entity =>
                    !MessagingTables.Owns(entity.ClrType) && entity.FindProperty(ShadowProperties.TenantId) is not null
                )
                .Select(entity => entity.GetTableName()!)
                .Distinct(StringComparer.Ordinal),
        ];

    private static async Task ProtectAsync(
        NpgsqlConnection connection,
        string schema,
        string table,
        string runtimeRole,
        CancellationToken cancellationToken
    )
    {
        var name = $"{Quote(schema)}.{Quote(table)}";
        // ALTER TABLE takes an exclusive lock even when it changes nothing, and every query on the table then
        // queues behind it. A table that is already protected is therefore left alone: re-running the Migrator
        // against a live system locks nothing.
        var sql = $"""
            DO $$
            BEGIN
              IF NOT (
                SELECT relrowsecurity AND relforcerowsecurity FROM pg_class
                WHERE oid = to_regclass(format('%I.%I', {Literal(schema)}, {Literal(table)}))
              ) THEN
                ALTER TABLE {name} ENABLE ROW LEVEL SECURITY;
                ALTER TABLE {name} FORCE ROW LEVEL SECURITY;
              END IF;
              IF NOT EXISTS (
                SELECT 1 FROM pg_policies
                WHERE schemaname = {Literal(schema)} AND tablename = {Literal(
                table
            )} AND policyname = '{RowLevelSecurity.Policy}'
              ) THEN
                CREATE POLICY {RowLevelSecurity.Policy} ON {name}
                  USING ({RowLevelSecurity.Predicate})
                  WITH CHECK ({RowLevelSecurity.Predicate});
              END IF;
            END
            $$;
            GRANT SELECT, INSERT, UPDATE, DELETE ON {name} TO {Quote(runtimeRole)};
            """;
        await ExecuteAsync(connection, sql, cancellationToken);
    }

    /// <summary>
    /// The predicate as this server writes it back, which is how a policy can be compared: PostgreSQL stores an
    /// expression, not its text.
    /// </summary>
    private static async Task<string> StoredPredicateAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken
    )
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await ExecuteAsync(
            connection,
            $"""
            CREATE TEMP TABLE policy_reference (tenant_id uuid) ON COMMIT DROP;
            CREATE POLICY reference ON pg_temp.policy_reference USING ({RowLevelSecurity.Predicate});
            """,
            cancellationToken
        );
        await using var command = new NpgsqlCommand(
            "SELECT pg_get_expr(polqual, polrelid) FROM pg_policy WHERE polrelid = 'pg_temp.policy_reference'::regclass",
            connection,
            transaction
        );
        var predicate = (string)(await command.ExecuteScalarAsync(cancellationToken))!;
        await transaction.RollbackAsync(cancellationToken);
        return predicate;
    }

    /// <summary>
    /// Default deny: every table of a module schema has a tenant column and exactly the platform's policy, or is
    /// exempt. A policy someone changed by hand has the right name and protects nothing.
    /// </summary>
    private static async Task EnsureEveryTableIsProtectedAsync(
        NpgsqlConnection connection,
        string schema,
        IEnumerable<string> exempt,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(UnprotectedTablesSql, connection);
        command.Parameters.Add(new NpgsqlParameter { Value = schema });
        command.Parameters.Add(new NpgsqlParameter { Value = exempt.ToArray() });
        command.Parameters.Add(
            new NpgsqlParameter { Value = await StoredPredicateAsync(connection, cancellationToken) }
        );

        List<string> unprotected = [];
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            unprotected.Add(reader.GetString(0));

        if (unprotected.Count > 0)
        {
            throw new PolicyCoverageException(
                $"Schema '{schema}': these tables have no tenant_id column, or their policies are not exactly the platform's, and are not exempt: "
                    + string.Join(", ", unprotected)
                    + "."
            );
        }
    }

    /// <summary>Without this, FORCE means nothing: a superuser or a BYPASSRLS role ignores every policy.</summary>
    private static async Task EnsureRuntimeRoleIsRestrictedAsync(
        NpgsqlConnection connection,
        string runtimeRole,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(
            "SELECT rolsuper OR rolbypassrls FROM pg_roles WHERE rolname = $1",
            connection
        );
        command.Parameters.Add(new NpgsqlParameter { Value = runtimeRole });
        var unrestricted = await command.ExecuteScalarAsync(cancellationToken);
        if (unrestricted is null)
            throw new PolicyCoverageException($"The runtime role '{runtimeRole}' does not exist.");

        if ((bool)unrestricted)
        {
            throw new PolicyCoverageException(
                $"The runtime role '{runtimeRole}' is a superuser or has BYPASSRLS: row-level security would not apply to it."
            );
        }
    }

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "DDL takes no parameters. Every identifier comes from the EF model or the Migrator's own configuration and is quoted."
    )]
    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static string Literal(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";

    /// <summary>Whoever stores permissions learns the names this version declares. Nobody does until a module of access exists.</summary>
    private async Task SyncPermissionsAsync(CancellationToken cancellationToken)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope)
        {
            foreach (var sync in scope.ServiceProvider.GetServices<IPermissionCatalogSync>())
            {
                var catalog = scope.ServiceProvider.GetRequiredService<IPermissionCatalog>();
                await sync.SyncAsync(catalog, cancellationToken);
            }
        }
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Information,
            Message = "Migrated schema {Schema}: {Tables} tenant tables protected."
        )]
        public static partial void Migrated(ILogger logger, string schema, int tables);
    }
}
