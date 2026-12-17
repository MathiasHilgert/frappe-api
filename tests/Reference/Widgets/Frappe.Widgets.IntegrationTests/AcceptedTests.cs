using System.Net;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>Long-running work answers 202 and points at a resource that shows its progress.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class AcceptedTests(WidgetsApp app)
{
    [Test]
    public async Task Inspection_IsAccepted_PointsAtTheWidget_AndHappensLater()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        using var created = await client.PostOnceAsync(
            "widgets",
            new { name = "Sprocket", parts = new[] { new { name = "Bolt", quantity = 1 } } }
        );
        var id = await created.Content.ReadFromJsonAsync<Guid>();

        using var accepted = await client.PostOnceAsync($"widgets/{id}/inspections");

        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(accepted.Headers.Location).IsEqualTo(created.Headers.Location);
        await Assert.That(await accepted.Content.ReadAsStringAsync()).IsEmpty();
        await FrappeApp.WaitUntilAsync(
            async () => (await app.LedgerAsync(tenant, id)).Contains("inspected", StringComparer.Ordinal),
            "the Worker inspects the widget"
        );
    }
}
