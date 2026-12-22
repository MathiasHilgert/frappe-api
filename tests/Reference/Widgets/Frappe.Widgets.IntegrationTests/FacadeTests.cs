using Frappe.Widgets.Contracts;
using Frappe.Widgets.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>What another module gets when it reads widgets: the owner's answer, inside its own unit of work.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class FacadeTests(WidgetsApp app)
{
    [Test]
    public async Task Facade_AnswersWithTheOwnersData_AndPassesNotFoundThrough()
    {
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        var id = await client.AssembleAsync(parts: 3);

        var found = await ReadAsync(client, id.Value);
        var missing = await ReadAsync(client, Guid.CreateVersion7());

        await Assert.That(found.Value).IsEqualTo(new WidgetOverview(id.Value, "Sprocket", "active", 3));
        await Assert.That(missing.Error.Code).IsEqualTo(WidgetErrors.NotFoundCode);
        await Assert.That(missing.Error.Kind).IsEqualTo(ErrorKind.NotFound);
    }

    [Test]
    public async Task Facade_NeverAnswersWithAnotherTenantsData()
    {
        var id = await app.WidgetsClientFor(await app.NewTenantAsync()).AssembleAsync();

        var seen = await ReadAsync(app.WidgetsClientFor(await app.NewTenantAsync()), id.Value);

        await Assert.That(seen.Error.Code).IsEqualTo(WidgetErrors.NotFoundCode);
    }

    [Test]
    public async Task Facade_ReadsInsideTheCallersTransaction()
    {
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        var id = await client.AssembleAsync("Before");
        Result<WidgetOverview>? inside = null;

        await client.ChangeAsync(
            async (services, token) =>
            {
#pragma warning disable RS0030 // A change that is undone, made behind the change tracker on purpose.
                await services
                    .GetRequiredService<WidgetsDbContext>()
                    .Database.ExecuteSqlAsync(
                        $"UPDATE widgets.widgets SET name = 'Uncommitted' WHERE id = {id.Value}",
                        token
                    );
#pragma warning restore RS0030
                inside = await services.GetRequiredService<IWidgetsFacade>().GetOverviewAsync(id.Value, token);
                return WidgetErrors.NoParts;
            }
        );

        await Assert.That(inside!.Value.Name).IsEqualTo("Uncommitted");
        await Assert.That((await ReadAsync(client, id.Value)).Value.Name).IsEqualTo("Before");
    }

    private static async Task<Result<WidgetOverview>> ReadAsync(FrappeClient client, Guid id)
    {
        Result<WidgetOverview>? read = null;
        await client.ReadAsync(
            async (services, token) =>
            {
                read = await services.GetRequiredService<IWidgetsFacade>().GetOverviewAsync(id, token);
                return Result.Success;
            }
        );
        return read!;
    }
}
