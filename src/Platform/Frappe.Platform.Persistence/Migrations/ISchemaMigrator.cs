namespace Frappe.Platform.Persistence.Migrations;

/// <summary>
/// Applies every module's migrations, then makes row-level security real: it enables and forces it on every
/// tenant-owned table, creates the tenant policy, grants the runtime role, and fails when a table is left
/// unprotected. A table declared global gets no policy and only the rights it declares. Last, it loads the
/// reference data each module ships.
/// </summary>
public interface ISchemaMigrator
{
    Task MigrateAsync(CancellationToken cancellationToken);
}
