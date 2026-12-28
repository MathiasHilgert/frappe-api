using System.Net;
using System.Text.Json;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>Numbered pages: a total that honors the filter, and an order in which no row repeats or goes missing.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class NumberedListTests(WidgetsApp app)
{
    [Test]
    public async Task List_IsReadByPageNumber_AndEveryPageSaysTheTotal()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        await CreateAsync(client, ("B", 1), ("C", 1), ("A", 1));

        var first = await PageAsync(client, "page=1&pageSize=2");
        var second = await PageAsync(client, "page=2&pageSize=2");
        var beyond = await PageAsync(client, "page=9&pageSize=2");

        await Assert.That(string.Join(',', first.Names)).IsEqualTo("A,B");
        await Assert.That(string.Join(',', second.Names)).IsEqualTo("C");
        await Assert.That(beyond.Names).IsEmpty();
        await Assert.That(new[] { first.Total, second.Total, beyond.Total }).IsEquivalentTo([3L, 3L, 3L]);
    }

    [Test]
    [Arguments("name", "A,B,C")]
    [Arguments("-name", "C,B,A")]
    [Arguments("parts", "C,A,B")]
    [Arguments("-parts", "B,A,C")]
    public async Task List_SortsByEveryFieldItAllows_BothWays(string sort, string expected)
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        await CreateAsync(client, ("A", 2), ("B", 3), ("C", 1));

        var page = await PageAsync(client, $"sort={sort}");

        await Assert.That(string.Join(',', page.Names)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("parts")]
    [Arguments("-parts")]
    public async Task List_OfRowsThatSortTheSame_ShowsEachOnce_AcrossPages(string sort)
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        await CreateAsync(client, ("C", 1), ("A", 1), ("D", 1), ("B", 1));

        List<string> read = [];
        for (var page = 1; page <= 4; page++)
            read.AddRange((await PageAsync(client, $"sort={sort}&page={page}&pageSize=1")).Names);

        // The order they were created in, whichever way the list is sorted.
        await Assert.That(string.Join(',', read)).IsEqualTo("C,A,D,B");
    }

    [Test]
    public async Task Filter_AppliesToThePageAndToItsTotal_AndNobodyElsesRowsCount()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        using var other = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        await CreateAsync(other, ("Theirs", 1));
        var created = await CreateAsync(client, ("A", 1), ("B", 1), ("C", 1));
        using var archived = await client.PostAsync(
            new Uri($"widgets/{created[1]}/archival", UriKind.Relative),
            content: null
        );
        archived.EnsureSuccessStatusCode();

        var active = await PageAsync(client, "status=active");
        var one = await PageAsync(client, "status=active&pageSize=1");
        var all = await PageAsync(client, "pageSize=1");

        await Assert.That(string.Join(',', active.Names)).IsEqualTo("A,C");
        await Assert.That(new[] { active.Total, one.Total, all.Total }).IsEquivalentTo([2L, 2L, 3L]);
    }

    [Test]
    [Arguments("page=0", "page", "platform.request.page_out_of_range")]
    [Arguments("page=2147483647", "page", "platform.request.page_out_of_range")]
    [Arguments("pageSize=101", "pageSize", "platform.request.limit_out_of_range")]
    [Arguments("sort=createdAt", "sort", "platform.request.unknown_sort_field")]
    [Arguments("sort=name,-name", "sort", "platform.request.several_sort_fields")]
    public async Task List_WithAnInvalidParameter_Answers400_NamingIt(string query, string field, string code)
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);

        using var response = await client.GetAsync(new Uri($"widgets/inventory?{query}", UriKind.Relative));

        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var error = problem.RootElement.GetProperty("errors")[0];
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(error.GetProperty("field").GetString()).IsEqualTo(field);
        await Assert.That(error.GetProperty("code").GetString()).IsEqualTo(code);
    }

    private static async Task<Guid[]> CreateAsync(HttpClient client, params (string Name, int Parts)[] widgets)
    {
        List<Guid> ids = [];
        foreach (var (name, count) in widgets)
        {
            var parts = Enumerable.Range(1, count).Select(part => new { name = $"Part {part}", quantity = 1 });
            using var created = await client.PostOnceAsync("widgets", new { name, parts });
            created.EnsureSuccessStatusCode();
            ids.Add(await created.Content.ReadFromJsonAsync<Guid>());
        }

        return [.. ids];
    }

    private static async Task<(string[] Names, long Total)> PageAsync(HttpClient client, string query)
    {
        var page = await client.GetFromJsonAsync<JsonElement>(new Uri($"widgets/inventory?{query}", UriKind.Relative));
        return (
            [.. page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString()!)],
            page.GetProperty("total").GetInt64()
        );
    }
}
