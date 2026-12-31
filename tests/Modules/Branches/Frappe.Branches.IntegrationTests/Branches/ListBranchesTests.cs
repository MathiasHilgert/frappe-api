using System.Net;
using System.Text.Json;

namespace Frappe.Branches.IntegrationTests.Branches;

[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class ListBranchesTests(BranchesApp app)
{
    [Test]
    public async Task Branches_ComeByName_AsAPersonOrdersThem_AndByPages()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        foreach (var name in new[] { "Zorba", "bar", "Ábaco", "Ñandú", "Palermo" })
            await client.NewAsync(name);

        List<string> names = [];
        var next = "branches?limit=2";
        while (next is not null)
        {
            var page = await client.JsonAsync(next);
            names.AddRange(page.GetProperty("items").EnumerateArray().Select(one => one.Text("name")));
            next = page.GetProperty("nextCursor").GetString() is { } cursor
                ? $"branches?limit=2&cursor={cursor}"
                : null;
        }

        await Assert.That(string.Join(' ', names)).IsEqualTo("Ábaco bar Ñandú Palermo Zorba");
    }

    [Test]
    public async Task EachOne_SaysItsTypeItsCityItsState_AndWhatItLacks()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        await client.NewAsync(type: "food_truck");

        var branch = (await client.JsonAsync("branches")).GetProperty("items").EnumerateArray().Single();

        await Assert
            .That((branch.Text("type"), branch.Text("state"), branch.Line("missing")))
            .IsEqualTo(("food_truck", "inPreparation", "stops"));
        await Assert.That(branch.GetProperty("locality").Text("code")).IsEqualTo(BranchSteps.BuenosAires);
    }

    [Test]
    public async Task BusinessWithNone_IsAnsweredAnEmptyPage()
    {
        using var client = app.Owner(await app.NewTenantAsync());

        var page = await client.JsonAsync("branches");

        await Assert.That(page.GetProperty("items").GetArrayLength()).IsEqualTo(0);
        await Assert.That(page.GetProperty("nextCursor").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    /// <summary>A page that ended before is not all there is: whoever reads starts again.</summary>
    [Test]
    public async Task CursorOfABranchThatIsGone_IsRefused()
    {
        using var client = app.Owner(await app.NewTenantAsync());
        await client.NewAsync("Alfa");
        await client.NewAsync("Beta");
        var page = await client.JsonAsync("branches?limit=1");
        await app.ExecuteAsOwnerAsync(
            $"DELETE FROM branches.branches WHERE id = '{page.GetProperty("items")[0].Id()}'"
        );

        using var refused = await client.GetAsync(
            BranchSteps.At($"branches?limit=1&cursor={page.GetProperty("nextCursor").GetString()}")
        );

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }
}
