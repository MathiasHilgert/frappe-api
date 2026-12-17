using System.Net;
using Frappe.Platform.Domain;
using Frappe.Widgets.Application.Widgets.DescribeWidget;
using Frappe.Widgets.Application.Widgets.GetWidgetLabel;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// The fixture's own runtime and its Api host are two replicas: each has its own memory, and they share Valkey.
/// </summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class CacheTests(WidgetsApp app)
{
    [Test]
    public async Task Value_IsReadOnceAndSharedByEveryReplica()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();

        var first = await LabelAsync(client, id);
        await RenameBehindTheCacheAsync(tenant, id);

        await Assert.That(first.Name).IsEqualTo("Sprocket");
        await Assert.That((await LabelAsync(client, id)).Name).IsEqualTo("Sprocket");
        await Assert.That((await LabelOverHttpAsync(tenant, id, "en")).Name).IsEqualTo("Sprocket");
    }

    [Test]
    public async Task Value_IsCachedPerLanguage_AndAChangeDropsEveryLanguageInEveryReplica()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();
        await DescribeAsync(client, id, "Turns", "Gira");

        await Assert.That((await LabelOverHttpAsync(tenant, id, "en")).Description).IsEqualTo("Turns");
        await Assert.That((await LabelOverHttpAsync(tenant, id, "es")).Description).IsEqualTo("Gira");
        await Assert.That((await LabelAsync(client, id)).Description).IsEqualTo("Turns");

        // This replica changes it; the other one only hears about it.
        await DescribeAsync(client, id, "Spins", "Rota");

        await Assert.That((await LabelAsync(client, id)).Description).IsEqualTo("Spins");
        await FrappeApp.WaitUntilAsync(
            async () =>
                await LabelOverHttpAsync(tenant, id, "en") is { Description: "Spins" }
                && await LabelOverHttpAsync(tenant, id, "es") is { Description: "Rota" },
            "the other replica dropped both languages",
            TimeSpan.FromSeconds(5)
        );
    }

    [Test]
    public async Task ChangeThatRollsBack_DropsNothing()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();
        await LabelAsync(client, id);
        await RenameBehindTheCacheAsync(tenant, id);

        var outcome = await client.ChangeAsync(
            async (services, token) =>
            {
                var handler = services.GetRequiredService<ICommandHandler<DescribeWidget, Result>>();
                var described = await handler.Handle(new(id, Text("Turns", "Gira")), token);
                return described.IsFailure ? described : WidgetErrors.NoParts;
            }
        );

        await Assert.That(outcome.Value!.Error).IsEqualTo(WidgetErrors.NoParts);
        await Assert.That((await LabelAsync(client, id)).Name).IsEqualTo("Sprocket");
    }

    [Test]
    public async Task AnotherTenant_NeverReadsTheValue()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();
        await LabelAsync(client, id);

        var stranger = app.WidgetsClientFor(await app.NewTenantAsync());
        var outcome = await stranger.AskAsync<GetWidgetLabel, Result<WidgetLabelResponse>>(new(id));

        await Assert.That(outcome.Value!.Error.Code).IsEqualTo(WidgetErrors.NotFoundCode);
    }

    [Test]
    public async Task Description_WithAnInvalidLocale_IsRefusedByField()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);

        using var refused = await client.PutAsJsonAsync(
            new Uri($"widgets/{id.Value}/description", UriKind.Relative),
            new { description = new Dictionary<string, string>(StringComparer.Ordinal) { ["es_AR"] = "Gira" } }
        );

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await refused.Content.ReadAsStringAsync()).Contains(LocalizedText.LocaleInvalidCode);
    }

    private static LocalizedText Text(string english, string spanish) =>
        LocalizedText
            .Create(new Dictionary<string, string>(StringComparer.Ordinal) { ["en"] = english, ["es"] = spanish })
            .Value;

    private static async Task DescribeAsync(FrappeClient client, WidgetId id, string english, string spanish)
    {
        var outcome = await client.SendAsync<DescribeWidget, Result>(new(id, Text(english, spanish)));
        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
    }

    private static async Task<WidgetLabelResponse> LabelAsync(FrappeClient client, WidgetId id)
    {
        var outcome = await client.AskAsync<GetWidgetLabel, Result<WidgetLabelResponse>>(new(id));
        return outcome.Value!.Value;
    }

    private async Task<WidgetLabelResponse> LabelOverHttpAsync(TenantId tenant, WidgetId id, string language)
    {
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        client.DefaultRequestHeaders.Add("Accept-Language", language);
        return (
            await client.GetFromJsonAsync<WidgetLabelResponse>(new Uri($"widgets/{id.Value}/label", UriKind.Relative))
        )!;
    }

    /// <summary>A change the platform knows nothing about, so whoever still says the old name read a copy.</summary>
    private Task RenameBehindTheCacheAsync(TenantId tenant, WidgetId id) =>
        app.ExecuteAsOwnerAsync(
            $"SET app.tenant_id = '{tenant}'; UPDATE widgets.widgets SET name = 'Renamed' WHERE id = '{id.Value}'"
        );
}
