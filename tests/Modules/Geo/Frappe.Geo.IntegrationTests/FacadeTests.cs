using Frappe.Geo.Application.Countries.GetCountry;
using Frappe.Geo.Contracts;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Localities;

namespace Frappe.Geo.IntegrationTests;

/// <summary>What another module gets when it asks about a place, from inside the work of one business.</summary>
[ClassDataSource<GeoApp>(Shared = SharedType.PerTestSession)]
public sealed class FacadeTests(GeoApp app)
{
    [Test]
    public async Task Facade_AnswersACountry_WithItsDefaults_AndItsCurrencies()
    {
        var country = await AskAsync((geo, token) => geo.GetCountryAsync("ar", token));
        var currencies = await AskAsync((geo, token) => geo.ListCurrenciesOfAsync("AR", token));

        await Assert
            .That(country.Value)
            .IsEqualTo(new GeoCountry("AR", "Argentina", "America/Argentina/Buenos_Aires", "ARS", IsRetired: false));
        await Assert.That(currencies.Value[0]).IsEqualTo(new GeoCurrency("ARS", 2, IsDefault: true));
        await Assert
            .That(currencies.Value.Select(currency => currency.Code))
            .IsEquivalentTo(["ARS", "BRL", "EUR", "USD"]);
    }

    [Test]
    public async Task Facade_AnswersADivision_WithTheTimeZoneItIsIn()
    {
        var division = await AskAsync((geo, token) => geo.GetDivisionAsync("ar-14014", token));

        GeoDivisionReference province = new("AR-14", "Córdoba", "province");
        var found = division.Value;
        await Assert
            .That((found.Code, found.Country, found.Kind, found.Name, found.TimeZone, found.IsRetired))
            .IsEqualTo(("AR-14014", "AR", "department", "Capital", "America/Argentina/Cordoba", false));

        // Another module shows where a place is from this one answer, as a client of the API does.
        await Assert.That(found.Parent).IsEqualTo(province);
        await Assert.That(found.Within).IsEquivalentTo([province], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Facade_AnswersALocality_WithTheDivisionAndTheTimeZoneItIsIn()
    {
        var locality = await AskAsync((geo, token) => geo.GetLocalityAsync("ar-14014010", token));

        GeoDivisionReference department = new("AR-14014", "Capital", "department");
        var found = locality.Value;
        await Assert
            .That((found.Code, found.Country, found.Name, found.TimeZone, found.IsRetired))
            .IsEqualTo(("AR-14014010", "AR", "Córdoba", "America/Argentina/Cordoba", false));
        await Assert.That(found.Division).IsEqualTo(department);
        await Assert
            .That(found.Within)
            .IsEquivalentTo([department, new("AR-14", "Córdoba", "province")], CollectionOrdering.Matching);
        await Assert.That(found.Government).IsEqualTo(new GeoDivisionReference("AR-140077", "Córdoba", "municipality"));
        await Assert.That(found.PartOf).IsNull();

        var piece = await AskAsync((geo, token) => geo.GetLocalityAsync("AR-1401401003", token));
        await Assert.That(piece.Value.PartOf).IsEqualTo(new GeoLocalityReference("AR-14014010", "Córdoba"));
    }

    /// <summary>The source gives none for a few: nobody can tell whether a point is near them.</summary>
    [Test]
    public async Task Locality_HasItsCentre_WhereItsSourceGivesOne()
    {
        var city = await AskAsync((geo, token) => geo.GetLocalityAsync("AR-02000010", token));
        var town = await AskAsync((geo, token) => geo.GetLocalityAsync("AR-06007110", token));

        await Assert.That(city.Value.Centre).IsEqualTo(new GeoPoint(-34.60841, -58.37214));
        await Assert.That(town.Value.Name).IsEqualTo("Yutuyaco");
        await Assert.That(town.Value.Centre).IsNull();
    }

    /// <summary>It says the same as the locality and its country do, and asks for it once.</summary>
    [Test]
    [Arguments("ar-14014010")]
    [Arguments("AR-06007110")]
    public async Task Site_SaysWhatFollowsFromBeingThere_InOneStatement(string code)
    {
        var locality = (await AskAsync((geo, token) => geo.GetLocalityAsync(code, token))).Value;
        var country = (await AskAsync((geo, token) => geo.GetCountryAsync(locality.Country, token))).Value;
        using var recorder = new StatementRecorder();

        var site = await AskAsync((geo, token) => geo.GetSiteAsync(code, token));

        await Assert
            .That(site.Value)
            .IsEqualTo(
                new GeoSite(
                    locality.Code,
                    locality.Name,
                    country.Code,
                    country.DefaultCurrency,
                    locality.TimeZone,
                    locality.Centre,
                    IsRetired: false
                )
            );
        await Assert.That(recorder.Statements).Count().IsEqualTo(1);
    }

    /// <summary>For whoever keeps the codes of some places and shows a list of them.</summary>
    [Test]
    public async Task SomePlaces_AreNamedInOneCall_AndACodeThatNeverWasIsLeftOut()
    {
        var named = await AskAsync(
            (geo, token) => geo.ListLocalityNamesAsync(["ar-14014010", "AR-99999999", "AR-02000010"], token)
        );
        var none = await AskAsync((geo, token) => geo.ListLocalityNamesAsync([], token));
        var many = await AskAsync(
            (geo, token) => geo.ListLocalityNamesAsync([.. Enumerable.Repeat("AR-14014010", 102)], token)
        );

        await Assert
            .That(string.Join(' ', named.Value.Select(place => place.Code).Order(StringComparer.Ordinal)))
            .IsEqualTo("AR-02000010 AR-14014010");
        await Assert.That(named.Value.Single(place => place.Code is "AR-14014010").Name).IsEqualTo("Córdoba");
        await Assert.That(none.Value).IsEmpty();
        await Assert.That(many.Error.Code).IsEqualTo("geo.locality.too_many");
    }

    [Test]
    public async Task Facade_ListsEveryLanguage()
    {
        var languages = await AskAsync((geo, token) => geo.ListLanguagesAsync(token));

        await Assert
            .That(languages.Value.Select(language => language.Tag))
            .IsEquivalentTo(["de", "en", "es", "es-AR", "fr", "it", "pt", "pt-BR"]);
        await Assert.That(languages.Value).Contains(new GeoLanguage("pt-BR", "Português (Brasil)", "ltr"));
    }

    [Test]
    public async Task Facade_PassesNotFoundThrough()
    {
        var country = await AskAsync((geo, token) => geo.GetCountryAsync("FR", token));
        var currencies = await AskAsync((geo, token) => geo.ListCurrenciesOfAsync("FR", token));
        var division = await AskAsync((geo, token) => geo.GetDivisionAsync("AR-00", token));
        var site = await AskAsync((geo, token) => geo.GetSiteAsync("AR-14", token));

        await Assert.That(country.Error.Code).IsEqualTo(CountryErrors.NotFoundCode);
        await Assert.That(currencies.Error.Code).IsEqualTo(CountryErrors.NotFoundCode);
        await Assert.That(division.Error.Code).IsEqualTo(DivisionErrors.NotFoundCode);
        await Assert.That(division.Error.Kind).IsEqualTo(ErrorKind.NotFound);
        await Assert.That(site.Error.Code).IsEqualTo(LocalityErrors.NotFoundCode);

        // A code is of one of the two: the facade does not answer a locality as a division, nor the other way.
        var mistaken = await AskAsync((geo, token) => geo.GetDivisionAsync("AR-14014010", token));
        var locality = await AskAsync((geo, token) => geo.GetLocalityAsync("AR-14", token));
        await Assert.That(mistaken.Error.Code).IsEqualTo(DivisionErrors.NotFoundCode);
        await Assert.That(locality.Error.Code).IsEqualTo(LocalityErrors.NotFoundCode);
    }

    [Test]
    public async Task Facade_ListsTheHolidaysOfAPlace_AndTheYearsItHasNoCalendarFor()
    {
        var holidays = await AskAsync(
            (geo, token) => geo.ListHolidaysAsync("ar", null, "ar-14014010", new(2093, 1, 1), new(2093, 3, 31), token)
        );
        var refused = await AskAsync(
            (geo, token) => geo.ListHolidaysAsync("AR", null, null, new(2093, 3, 31), new(2093, 1, 1), token)
        );

        await Assert.That(holidays.Value.Holidays).IsEmpty();
        await Assert
            .That(holidays.Value.Missing)
            .IsEquivalentTo(["AR/2093", "AR-14/2093", "AR-140077/2093"], CollectionOrdering.Matching);
        await Assert.That(refused.Error.Kind).IsEqualTo(ErrorKind.Validation);
    }

    /// <summary>Asks the way another module does: with the facade of the scope a business is working in.</summary>
    internal static async Task<T> AskAsync<T>(GeoApp app, Func<IGeoFacade, CancellationToken, ValueTask<T>> ask)
    {
        var client = app.ClientFor(await app.NewTenantAsync());
        T? answer = default;
        await client.RunAsync<GetCountry, IQueryHandler<GetCountry, Result<CountryDetails>>, Result>(
            async (services, token) =>
            {
                answer = await ask(services.GetRequiredService<IGeoFacade>(), token);
                return Result.Success;
            }
        );
        return answer!;
    }

    private Task<T> AskAsync<T>(Func<IGeoFacade, CancellationToken, ValueTask<T>> ask) => AskAsync(app, ask);
}
