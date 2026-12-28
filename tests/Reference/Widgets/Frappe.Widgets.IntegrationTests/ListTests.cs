using System.Net;
using System.Text.Json;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>Lists are pages: a cursor by default, explicit filters, and only the sort fields the endpoint allows.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class ListTests(WidgetsApp app)
{
    [Test]
    public async Task List_IsReadPageByPage_InCreationOrder_UntilTheCursorEnds()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        var created = await CreateAsync(client, "A", "B", "C", "D", "E");

        var (first, cursor1) = await PageAsync(client, "widgets?limit=2");
        var (second, cursor2) = await PageAsync(client, $"widgets?limit=2&cursor={cursor1}");
        var (third, cursor3) = await PageAsync(client, $"widgets?limit=2&cursor={cursor2}");

        await Assert.That(first).IsEquivalentTo(created[..2]);
        await Assert.That(second).IsEquivalentTo(created[2..4]);
        await Assert.That(third).IsEquivalentTo(created[4..]);
        await Assert.That(cursor3).IsNull();
    }

    [Test]
    public async Task List_SortedDescending_ReadsNewestFirst_AcrossPages()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        var created = await CreateAsync(client, "A", "B", "C");

        var (first, cursor) = await PageAsync(client, "widgets?sort=-createdAt&limit=2");
        var (second, end) = await PageAsync(client, $"widgets?sort=-createdAt&limit=2&cursor={cursor}");

        await Assert.That(first).IsEquivalentTo([created[2], created[1]]);
        await Assert.That(second).IsEquivalentTo([created[0]]);
        await Assert.That(end).IsNull();
    }

    [Test]
    public async Task List_FilteredByStatus_ReturnsOnlyThatState()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        var created = await CreateAsync(client, "A", "B", "C");
        using var archived = await client.PostAsync(
            new Uri($"widgets/{created[1]}/archival", UriKind.Relative),
            content: null
        );

        var (active, _) = await PageAsync(client, "widgets?status=active");
        var (gone, _) = await PageAsync(client, "widgets?status=archived");

        await Assert.That(active).IsEquivalentTo([created[0], created[2]]);
        await Assert.That(gone).IsEquivalentTo([created[1]]);
    }

    [Test]
    public async Task List_OfOneTenant_NeverShowsAnother()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        using var other = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        await CreateAsync(client, "A", "B");

        var (items, _) = await PageAsync(other, "widgets");

        await Assert.That(items).IsEmpty();
    }

    [Test]
    [Arguments("sort=name", "sort", "platform.request.unknown_sort_field")]
    [Arguments("sort=-createdAt,price", "sort", "platform.request.unknown_sort_field")]
    [Arguments("sort=-createdAt,createdAt", "sort", "platform.request.several_sort_fields")]
    [Arguments("limit=0", "limit", "platform.request.limit_out_of_range")]
    [Arguments("limit=101", "limit", "platform.request.limit_out_of_range")]
    [Arguments("cursor=nope", "cursor", "platform.request.invalid_cursor")]
    [Arguments("status=broken", "status", "platform.request.unknown_value")]
    public async Task List_WithAnInvalidParameter_Answers400_NamingIt(string query, string field, string code)
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);

        using var response = await client.GetAsync(new Uri($"widgets?{query}", UriKind.Relative));

        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var error = problem.RootElement.GetProperty("errors")[0];
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(error.GetProperty("field").GetString()).IsEqualTo(field);
        await Assert.That(error.GetProperty("code").GetString()).IsEqualTo(code);
    }

    [Test]
    public async Task List_WithSeveralInvalidParameters_NamesThemAll()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);

        using var response = await client.GetAsync(new Uri("widgets?sort=name&limit=500&cursor=x", UriKind.Relative));

        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        string[] fields =
        [
            .. problem
                .RootElement.GetProperty("errors")
                .EnumerateArray()
                .Select(error => error.GetProperty("field").GetString()!)
                .Order(StringComparer.Ordinal),
        ];
        await Assert.That(fields).IsEquivalentTo(["cursor", "limit", "sort"]);
    }

    private static async Task<Guid[]> CreateAsync(HttpClient client, params string[] names)
    {
        List<Guid> ids = [];
        foreach (var name in names)
        {
            using var created = await client.PostOnceAsync(
                "widgets",
                new { name, parts = new[] { new { name = "Bolt", quantity = 1 } } }
            );
            created.EnsureSuccessStatusCode();
            ids.Add(await created.Content.ReadFromJsonAsync<Guid>());
        }

        return [.. ids];
    }

    private static async Task<(Guid[] Ids, string? NextCursor)> PageAsync(HttpClient client, string url)
    {
        using var response = await client.GetAsync(new Uri(url, UriKind.Relative));
        response.EnsureSuccessStatusCode();
        using var page = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return (
            [
                .. page
                    .RootElement.GetProperty("items")
                    .EnumerateArray()
                    .Select(item => item.GetProperty("id").GetGuid()),
            ],
            page.RootElement.GetProperty("nextCursor").GetString()
        );
    }
}
