namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// Stores the permission names the code declares. The module that owns access implements it; the Migrator calls it
/// after the migrations, so a new permission exists before the code that asks for it runs.
/// </summary>
public interface IPermissionCatalogSync
{
    Task SyncAsync(IPermissionCatalog catalog, CancellationToken cancellationToken);
}
