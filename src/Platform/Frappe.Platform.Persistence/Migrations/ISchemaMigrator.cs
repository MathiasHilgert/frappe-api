namespace Frappe.Platform.Persistence.Migrations;

/// <summary>
/// Applies every module's migrations, then makes row-level security real: it enables and forces it on every
/// tenant-owned table, creates the tenant policy, grants the runtime role, and fails when a table is left
/// unprotected.
/// </summary>
public interface ISchemaMigrator
{
    Task MigrateAsync(CancellationToken cancellationToken);
}
