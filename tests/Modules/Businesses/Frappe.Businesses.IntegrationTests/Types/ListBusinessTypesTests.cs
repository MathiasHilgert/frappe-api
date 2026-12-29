using System.Text.Json;
using Frappe.Businesses.Infrastructure.Persistence.Types;
using Frappe.Businesses.Infrastructure.Tenancy;
using Frappe.Platform.Testing;

namespace Frappe.Businesses.IntegrationTests.Types;

/// <summary>What a business can be is read by anybody, in their language and in the order somebody thought of.</summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class ListBusinessTypesTests(BusinessesApp app)
{
    [Test]
    [Arguments("en", "Grill house", "Fire on, meat just right and a smell that fills the street.")]
    [Arguments("es", "Asador", "El fuego encendido, la carne en su punto y un aroma que llena la calle.")]
    [Arguments("es-AR", "Parrilla", "El fuego prendido, la carne en su punto y un aroma que llena la cuadra.")]
    [Arguments("ja", "Grill house", "Fire on, meat just right and a smell that fills the street.")]
    public async Task Types_AreInTheLanguageOfWhoeverReads(string language, string name, string description)
    {
        using var client = app.Http();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);

        var grill = (await client.JsonAsync("v1/business-types?pageSize=100"))
            .GetProperty("items")
            .EnumerateArray()
            .Single(type => type.GetProperty("code").GetString() is "grill_house");

        await Assert.That(grill.GetProperty("name").GetString()).IsEqualTo(name);
        await Assert.That(grill.GetProperty("description").GetString()).IsEqualTo(description);
    }

    /// <summary>The system does not speak German, and these names are written in it.</summary>
    [Test]
    [Arguments("v1/business-types", "de", "de")]
    [Arguments("v1/business-types", "es-AR", "es-AR")]
    [Arguments("v1/business-types", "ja", "en")]
    [Arguments("v1/business-types?page=0", "de", "en")]
    [Arguments("v1/businesses", "de", "de")]
    public async Task Answer_SaysTheLanguageItsNamesAreIn_AndAnErrorTheOneOfTheSystem(
        string route,
        string asked,
        string said
    )
    {
        using var client = app.Person(Guid.CreateVersion7());
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(asked);

        using var response = await client.GetAsync(new Uri(route, UriKind.Relative));

        await Assert.That(response.Content.Headers.ContentLanguage).IsEquivalentTo([said]);
    }

    [Test]
    public async Task Types_ComeInTheOrderOfTheFile_ByPages()
    {
        var listed = (await BusinessTypeReferenceData.ReadAsync(CancellationToken.None)).Select(type => type.Code);
        using var client = app.Http();

        var first = await client.JsonAsync("v1/business-types?page=1&pageSize=5");
        var rest = await client.JsonAsync("v1/business-types?page=2&pageSize=5");

        await Assert
            .That(string.Join(',', CodesOf(first).Concat(CodesOf(rest))))
            .IsEqualTo(string.Join(',', listed.Take(10)));
        await Assert.That(CodesOf(first).Last()).IsNotEqualTo("other");
    }

    /// <summary>A business says what is eaten. How it serves is of each of its branches.</summary>
    [Test]
    public async Task Types_SayWhatIsEaten_AndNotHowItIsServed()
    {
        using var client = app.Http();

        var codes = CodesOf(await client.JsonAsync("v1/business-types?pageSize=100"));

        await Assert
            .That(string.Join(' ', codes))
            .IsEqualTo("restaurant cafe bar brewery pizzeria grill_house burger_place ice_cream_shop bakery other");
    }

    /// <summary>What a business chose before stays, with its name; nobody chooses it again.</summary>
    [Test]
    public async Task RetiredType_IsKeptByWhoeverHasIt_AndOfferedToNobody()
    {
        var person = Guid.CreateVersion7();
        var business = await app.NewBusinessAsync(person);
        await app.ExecuteAsOwnerAsync(
            $$"""
            INSERT INTO businesses.business_types
            SELECT (jsonb_populate_record(type, '{"id": "food_truck", "is_retired": true}')).*
            FROM businesses.business_types AS type WHERE id = 'other';
            UPDATE businesses.profiles SET main_type = 'food_truck' WHERE id = '{{business}}';
            """
        );

        using var client = app.Person(person);
        var read = await client.JsonAsync($"v1/businesses/{business}");
        await Assert.That(read.GetProperty("profile").GetRawText()).Contains("food_truck");
        await Assert
            .That(CodesOf(await client.JsonAsync("v1/business-types?pageSize=100")))
            .DoesNotContain("food_truck");
        using var refused = await client.CreateAsync(BusinessSteps.Named("La Ruta", "food_truck"));
        await Assert.That((int)refused.StatusCode).IsEqualTo(400);
    }

    [Test]
    public async Task EveryType_SaysItsNameAndItsDescription_InTheLanguagesOfThePlatform()
    {
        string[] languages = ["de", "en", "es", "fr", "it", "pt", "pt-BR"];

        foreach (var type in await BusinessTypeReferenceData.ReadAsync(CancellationToken.None))
        {
            // Where Brazil says the same as Portugal, the file writes it once.
            var needed = languages.Where(language => language is not "pt-BR");
            await Assert.That(needed.Except(type.Name.Keys, StringComparer.Ordinal)).IsEmpty().Because(type.Code);
            await Assert
                .That(languages.Except(type.Description.Keys, StringComparer.Ordinal))
                .IsEmpty()
                .Because(type.Code);
        }
    }

    /// <summary>What the translator is told of a text, in the language the text is written in.</summary>
    [Test]
    public async Task ContextOfATranslation_IsSaid_InTheLanguagesOfThePlatform()
    {
        string[] languages = ["de", "en", "es", "fr", "it", "pt"];
        await using var file = typeof(OwnerAuthorizer).Assembly.GetManifestResourceStream("text-context.json")!;
        using var said = await JsonDocument.ParseAsync(file);

        await Assert.That(said.RootElement.EnumerateObject().Count()).IsEqualTo(3);
        foreach (var text in said.RootElement.EnumerateObject())
        {
            var written = text.Value.EnumerateObject().Select(language => language.Name);
            await Assert.That(languages.Except(written, StringComparer.Ordinal)).IsEmpty().Because(text.Name);
        }
    }

    [Test]
    public async Task Catalogue_LoadedAgain_ChangesNothing()
    {
        const string state =
            "SELECT string_agg(xmin::text, ',' ORDER BY id) FROM businesses.business_types WHERE NOT is_retired";
        var before = await app.ScalarAsOwnerAsync<string>(state);

        await app.MigrateAsync(FrappeApp.RuntimeRole);

        await Assert.That(await app.ScalarAsOwnerAsync<string>(state)).IsEqualTo(before);
    }

    private static IEnumerable<string> CodesOf(System.Text.Json.JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(type => type.GetProperty("code").GetString()!);
}
