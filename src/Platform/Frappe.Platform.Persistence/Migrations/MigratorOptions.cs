using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Persistence.Migrations;

/// <summary>How the Migrator host reaches PostgreSQL.</summary>
public sealed class MigratorOptions
{
    public const string Section = "Migrator";

    /// <summary>
    /// The connection string of the owner role, which creates schemas and tables. Runtime hosts never have it. The role is a superuser or
    /// has <c>BYPASSRLS</c>: a migration that checks the rows there are, such as one that validates a foreign key between tables of tenants,
    /// has to see them all, and stops with an error of PostgreSQL when a policy would hide some.
    /// </summary>
    [Required]
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>
    /// The role runtime hosts connect with. The Migrator grants it access to module tables and refuses to finish
    /// when it is a superuser or can bypass row-level security.
    /// </summary>
    [Required]
    public string RuntimeRole { get; set; } = "frappe_runtime";

    /// <summary>
    /// The role that reads, seals and cleans the audit, and does nothing else. Only the Jobs host connects with it. The
    /// Migrator refuses to finish when it does not exist, or when the runtime role can act as it.
    /// </summary>
    [Required]
    public string AuditorRole { get; set; } = "frappe_auditor";

    /// <summary>
    /// How long a migration, or the Migrator's own DDL, waits for a table lock before failing. A statement that waits for an
    /// exclusive lock blocks every query that arrives after it, so it must not wait long.
    /// </summary>
    public TimeSpan LockTimeout { get; set; } = TimeSpan.FromSeconds(10);
}
