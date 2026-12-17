using System.Data.Common;
using EntityFramework.Exceptions.PostgreSQL;
using Frappe.Platform.Persistence.Internal;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Frappe.Platform.Persistence.Migrations;

/// <summary>The one place that configures a module DbContext, for runtime hosts, the Migrator and design-time tools.</summary>
public static class ModuleDbContextFactory
{
    /// <summary>The migrations history table. Each module keeps its own, inside its schema.</summary>
    public const string HistoryTable = "__ef_migrations_history";

    // Shared by every context: EF Core builds one internal service provider per distinct set of interceptors,
    // so new instances per scope would build a provider per request.
    private static readonly IInterceptor[] Interceptors =
    [
        new ModuleSaveInterceptor(),
        new PersonalMaterializationInterceptor(),
    ];

    /// <summary>Creates a module DbContext outside dependency injection, to migrate it or to scaffold a migration.</summary>
    public static ModuleDbContext Create(Type context, string schema, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(context);
        var builder = (DbContextOptionsBuilder)
            Activator.CreateInstance(typeof(DbContextOptionsBuilder<>).MakeGenericType(context))!;
        builder.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(HistoryTable, schema));
        Configure(builder);

        var created = (ModuleDbContext)Activator.CreateInstance(context, builder.Options)!;
        if (!string.Equals(created.Schema, schema, StringComparison.Ordinal))
        {
            created.Dispose();
            throw new InvalidOperationException(
                $"{context.Name} maps the schema '{created.Schema}', but its module is '{schema}': a DbContext maps only its own schema."
            );
        }

        return created;
    }

    internal static void Configure(DbContextOptionsBuilder builder, string schema, DbConnection connection)
    {
        builder.UseNpgsql(connection, npgsql => npgsql.MigrationsHistoryTable(HistoryTable, schema));
        Configure(builder);
    }

    private static void Configure(DbContextOptionsBuilder builder) =>
        builder.UseSnakeCaseNamingConvention().UseExceptionProcessor().AddInterceptors(Interceptors);
}
