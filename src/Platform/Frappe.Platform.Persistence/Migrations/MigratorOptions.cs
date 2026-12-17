using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Persistence.Migrations;

/// <summary>How the Migrator host reaches PostgreSQL.</summary>
public sealed class MigratorOptions
{
    public const string Section = "Migrator";

    /// <summary>The connection string of the owner role, which creates schemas and tables. Runtime hosts never have it.</summary>
    [Required]
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>
    /// The role runtime hosts connect with. The Migrator grants it access to module tables and refuses to finish
    /// when it is a superuser or can bypass row-level security.
    /// </summary>
    [Required]
    public string RuntimeRole { get; set; } = "frappe_runtime";

    /// <summary>
    /// How long a migration, or the Migrator's own DDL, waits for a table lock before failing. A statement that waits for an
    /// exclusive lock blocks every query that arrives after it, so it must not wait long.
    /// </summary>
    public TimeSpan LockTimeout { get; set; } = TimeSpan.FromSeconds(10);
}
