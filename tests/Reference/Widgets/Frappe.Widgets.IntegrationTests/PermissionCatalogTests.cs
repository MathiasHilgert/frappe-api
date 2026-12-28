using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Widgets.IntegrationTests;

[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(nameof(MigratorTests))]
public sealed class PermissionCatalogTests(WidgetsApp app)
{
    [Test]
    public async Task Catalog_HoldsEveryPermissionTheModulesAskFor_Once()
    {
        var catalog = app.Services.GetRequiredService<IPermissionCatalog>();

        var names = catalog.Permissions.Select(permission => permission.Name).ToList();

        await Assert.That(names).IsEquivalentTo([.. WidgetsClient.Permissions, PictureUploads.Permission]);
        await Assert
            .That(catalog.Permissions)
            .Contains(
                new PermissionDescriptor("widgets.widget.assemble", "widgets", "widget", "assemble", IsToLook: false)
            );
    }

    [Test]
    public async Task Migrator_HandsTheCatalogToWhoeverStoresIt()
    {
        RecordingSync sync = new();

        await app.MigrateAsync(FrappeApp.RuntimeRole, services => services.AddSingleton<IPermissionCatalogSync>(sync));

        await Assert.That(sync.Names).IsEquivalentTo([.. WidgetsClient.Permissions, PictureUploads.Permission]);
    }

    private sealed class RecordingSync : IPermissionCatalogSync
    {
        public List<string> Names { get; } = [];

        public Task SyncAsync(IPermissionCatalog catalog, CancellationToken cancellationToken)
        {
            Names.AddRange(catalog.Permissions.Select(permission => permission.Name));
            return Task.CompletedTask;
        }
    }
}
