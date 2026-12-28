using System.Net;

namespace Frappe.Businesses.IntegrationTests.Businesses;

[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class ListBusinessesTests(BusinessesApp app)
{
    private readonly Guid _person = Guid.CreateVersion7();

    [Test]
    public async Task Businesses_ComeByName_AsAPersonExpects_PageByPage()
    {
        foreach (var name in (string[])["Zorba", "bar Uno", "Ábaco", "Bar Dos", "abeja"])
            await app.NewBusinessAsync(_person, name);

        await app.NewBusinessAsync(Guid.CreateVersion7(), "Ajeno");
        using var client = app.Person(_person);

        List<string> names = [];
        var next = "v1/businesses?limit=2";
        for (var page = 0; page < 3; page++)
        {
            var read = await client.JsonAsync(next);
            names.AddRange(
                read.GetProperty("items").EnumerateArray().Select(one => one.GetProperty("name").GetString()!)
            );
            next = $"v1/businesses?limit=2&cursor={read.GetProperty("nextCursor").GetString()}";
        }

        await Assert.That(string.Join(',', names)).IsEqualTo("Ábaco,abeja,Bar Dos,bar Uno,Zorba");
    }

    [Test]
    public async Task TwoOfTheSameName_AreBothInThePages()
    {
        var made = new[] { await app.NewBusinessAsync(_person, "Noche"), await app.NewBusinessAsync(_person, "Noche") };
        using var client = app.Person(_person);

        var first = await client.JsonAsync("v1/businesses?limit=1");
        var second = await client.JsonAsync(
            $"v1/businesses?limit=1&cursor={first.GetProperty("nextCursor").GetString()}"
        );

        await Assert
            .That(new[] { first, second }.Select(page => page.GetProperty("items")[0].GetProperty("id").GetGuid()))
            .IsEquivalentTo(made);
    }

    [Test]
    public async Task OneThatNobodyEntersAnyMore_IsNotThere_AndOneThatIsClosing_Is()
    {
        var closing = await app.NewBusinessAsync(_person, "Cerrando");
        await app.BringToAsync(closing, "closing");
        await app.BringToAsync(await app.NewBusinessAsync(_person, "Archivado"), "archived");
        await app.BringToAsync(await app.NewBusinessAsync(_person, "Borrado"), "erased");
        using var client = app.Person(_person);

        var only = (await client.JsonAsync("v1/businesses")).GetProperty("items").EnumerateArray().Single();

        await Assert.That(only.GetProperty("id").GetGuid()).IsEqualTo(closing);
        await Assert.That(only.GetProperty("state").GetString()).IsEqualTo("closing");
        await Assert
            .That(only.GetProperty("closesOn").GetDateTimeOffset())
            .IsGreaterThan(TimeProvider.System.GetUtcNow());
        await Assert.That(only.GetProperty("role").GetString()).IsEqualTo("primaryOwner");
        await Assert.That(only.GetProperty("mainType").GetProperty("name").GetString()).IsEqualTo("Restaurant");
    }

    [Test]
    public async Task PlaceInTheListOfSomebodyElse_IsRefused()
    {
        var theirs = Guid.CreateVersion7();
        await app.NewBusinessAsync(theirs, "Ajeno A");
        await app.NewBusinessAsync(theirs, "Ajeno B");
        await app.NewBusinessAsync(_person, "Zorba");
        using var them = app.Person(theirs);
        using var client = app.Person(_person);
        var cursor = (await them.JsonAsync("v1/businesses?limit=1")).GetProperty("nextCursor").GetString();

        using var response = await client.GetAsync(BusinessSteps.At($"v1/businesses?cursor={cursor}"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task WhoeverHasNone_IsAnsweredAnEmptyPage()
    {
        using var client = app.Person(_person);

        var page = await client.JsonAsync("v1/businesses");

        await Assert.That(page.GetProperty("items").GetArrayLength()).IsEqualTo(0);
    }
}
