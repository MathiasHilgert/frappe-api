using System.Net;
using System.Text.Json;

namespace Frappe.Geo.IntegrationTests;

/// <summary>
/// Addresses, end to end against the two providers as their documentation describes them. No test runs against the
/// real Google: it needs a key.
/// </summary>
[ClassDataSource<GeoApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(GeoApp.Addresses)]
public sealed class AddressTests(GeoApp app)
{
    private const string Typed = "Av Corrientes 1234";

    [Before(Test)]
    public async Task ForgetTheDayAsync()
    {
        app.AddressProviders.Reset();
        await app.ExecuteAsOwnerAsync("DELETE FROM geo.address_usage");
    }

    [Test]
    public async Task Text_IsSuggestedByTheFirstProvider_AndTheChosenOneBecomesAnAddressWithOurLocality()
    {
        var suggested = await PostAsync(
            "v1/countries/AR/address-suggestions",
            new { text = Typed, session = "form-1" }
        );

        var suggestion = suggested.GetProperty("suggestions")[0];
        await Assert.That(suggested.GetProperty("suggestions").GetArrayLength()).IsEqualTo(1);
        await Assert.That(suggestion.GetProperty("id").GetString()).IsEqualTo($"google:{AddressServers.Place}");
        await Assert.That(suggestion.GetProperty("mainText").GetString()).IsEqualTo("Av. Corrientes 1234");
        await Assert.That(suggested.GetProperty("attribution").GetString()).IsEqualTo("Powered by Google");
        await Assert.That(suggested.GetProperty("reason").ValueKind).IsEqualTo(JsonValueKind.Null);

        var resolved = await PostAsync(
            "v1/countries/AR/address-resolutions",
            new { suggestion = suggestion.GetProperty("id").GetString() }
        );

        var address = resolved.GetProperty("address");
        await Assert.That(address.GetProperty("street").GetString()).IsEqualTo("Avenida Corrientes");
        await Assert.That(address.GetProperty("number").GetString()).IsEqualTo("1234");
        await Assert.That(address.GetProperty("postalCode").GetString()).IsEqualTo("S2000");
        await Assert.That(address.GetProperty("latitude").GetDouble()).IsEqualTo(-32.9511);
        await Assert.That(address.GetProperty("longitude").GetDouble()).IsEqualTo(-60.6437);

        // Google speaks in names: the one locality called Rosario under Santa Fe, three levels up, is the one meant.

        // The locality comes whole, as the catalogue lists it: nothing else is asked to show where the address is.
        var locality = address.GetProperty("locality");
        await Assert.That(CountryRouteTests.Named(locality)).IsEqualTo("AR-82084270 Rosario");
        await Assert
            .That(CountryRouteTests.Chain(locality))
            .IsEquivalentTo(
                ["AR-82084 Rosario (department)", "AR-82 Santa Fe (province)"],
                CollectionOrdering.Matching
            );
        await Assert
            .That(CountryRouteTests.Named(locality.GetProperty("division")))
            .IsEqualTo("AR-82084 Rosario (department)");
    }

    [Test]
    public async Task WhatLeavesThePlatform_CarriesTheKeyInAHeader_AndTheTextInABody_NeverInAUrl()
    {
        await PostAsync("v1/countries/AR/address-suggestions", new { text = Typed, session = "form-1" });
        await PostAsync("v1/countries/AR/address-resolutions", new { suggestion = $"google:{AddressServers.Place}" });

        var calls = app.AddressProviders.Calls;
        await Assert.That(calls.Count).IsEqualTo(2);
        await Assert
            .That(calls.All(call => string.Equals(call.Key, AddressServers.Key, StringComparison.Ordinal)))
            .IsTrue();
        await Assert
            .That(calls.Any(call => call.Path.Contains("Corrientes", StringComparison.OrdinalIgnoreCase)))
            .IsFalse();
        await Assert
            .That(calls.Any(call => call.Path.Contains(AddressServers.Key, StringComparison.Ordinal)))
            .IsFalse();
        using var asked = JsonDocument.Parse(calls[0].Body);
        await Assert.That(asked.RootElement.GetProperty("input").GetString()).IsEqualTo(Typed);
        await Assert.That(asked.RootElement.GetProperty("includedRegionCodes")[0].GetString()).IsEqualTo("AR");
        await Assert.That(asked.RootElement.GetProperty("sessionToken").GetString()).IsEqualTo("form-1");
    }

    [Test]
    public async Task FirstProviderDown_TheNextOneAnswers_AndResolvesItsOwnSuggestion()
    {
        app.AddressProviders.GoogleIsDown = true;

        var suggested = await PostAsync("v1/countries/AR/address-suggestions", new { text = Typed });

        // Georef gave the address twice and a street with no number: one suggestion is left.
        var suggestions = suggested.GetProperty("suggestions");
        await Assert.That(suggestions.GetArrayLength()).IsEqualTo(1);
        var id = suggestions[0].GetProperty("id").GetString()!;
        await Assert.That(id).StartsWith("georef:");
        // Georef's own line names the department: the one given names the locality.
        await Assert
            .That(suggestions[0].GetProperty("text").GetString())
            .IsEqualTo("AV CORRIENTES 1234, Rosario, Santa Fe");
        await Assert.That(suggestions[0].GetProperty("secondaryText").GetString()).IsEqualTo("Rosario, Santa Fe");
        await Assert.That(suggested.GetProperty("attribution").GetString()).Contains("Georef");

        var resolved = await PostAsync("v1/countries/AR/address-resolutions", new { suggestion = id });

        var address = resolved.GetProperty("address");

        // The locality comes whole, as the catalogue lists it: nothing else is asked to show where the address is.
        var locality = address.GetProperty("locality");
        await Assert.That(CountryRouteTests.Named(locality)).IsEqualTo("AR-82084270 Rosario");
        await Assert
            .That(CountryRouteTests.Chain(locality))
            .IsEquivalentTo(
                ["AR-82084 Rosario (department)", "AR-82 Santa Fe (province)"],
                CollectionOrdering.Matching
            );
        await Assert
            .That(CountryRouteTests.Named(locality.GetProperty("division")))
            .IsEqualTo("AR-82084 Rosario (department)");
        await Assert.That(address.GetProperty("text").GetString()).IsEqualTo("AV CORRIENTES 1234, Rosario, Santa Fe");
        await Assert.That(address.GetProperty("number").GetString()).IsEqualTo("1234");
        await Assert.That(address.GetProperty("postalCode").ValueKind).IsEqualTo(JsonValueKind.Null);
        var georef = app.AddressProviders.Calls.Where(call => call.IsTo("georef.test")).ToList();
        await Assert.That(georef.Count).IsEqualTo(2);
        await Assert.That(georef.All(call => call.Is("POST", "/api/direcciones"))).IsTrue();
    }

    [Test]
    public async Task FirstProviderThatNeverAnswers_IsGivenUpWithinItsTime()
    {
        app.AddressProviders.GoogleHangs = true;
        var started = TimeProvider.System.GetTimestamp();

        app.Logs.Listen();
        JsonElement suggested;
        try
        {
            suggested = await PostAsync("v1/countries/AR/address-suggestions", new { text = Typed });
        }
        finally
        {
            app.Logs.Stop();
        }

        await Assert.That(app.Logs.Text).Contains("did not answer (Timeout)");

        await Assert.That(suggested.GetProperty("suggestions")[0].GetProperty("id").GetString()!).StartsWith("georef:");
        await Assert.That(TimeProvider.System.GetElapsedTime(started)).IsLessThan(TimeSpan.FromSeconds(10));
    }

    [Test]
    public async Task CapOfTheDayReached_TheProviderIsNotCalledAgain_AndTheNextOneAnswers()
    {
        for (var call = 0; call < 5; call++)
            await PostAsync("v1/countries/AR/address-suggestions", new { text = Typed });

        var sixth = await PostAsync("v1/countries/AR/address-suggestions", new { text = Typed });

        await Assert.That(sixth.GetProperty("suggestions")[0].GetProperty("id").GetString()!).StartsWith("georef:");
        await Assert.That(app.AddressProviders.Calls.Count(call => call.IsTo("google.test"))).IsEqualTo(5);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<int>(
                    "SELECT count FROM geo.address_usage WHERE provider = 'google' AND operation = 'Suggest'"
                )
            )
            .IsEqualTo(5);

        // A resolution is counted on its own: the cap of suggestions does not close it.
        var resolved = await PostAsync(
            "v1/countries/AR/address-resolutions",
            new { suggestion = $"google:{AddressServers.Place}" }
        );
        await Assert.That(resolved.GetProperty("address").ValueKind).IsEqualTo(JsonValueKind.Object);
    }

    [Test]
    [Arguments(true, true, "providerUnavailable")]
    [Arguments(false, true, "capReached")]
    public async Task NoProviderLeft_AnswersNoSuggestions_WithTheReason_NotAnError(
        bool googleDown,
        bool georefCapped,
        string reason
    )
    {
        app.AddressProviders.GoogleIsDown = googleDown;
        app.AddressProviders.GeorefIsDown = googleDown;
        if (!googleDown && georefCapped)
            await app.ExecuteAsOwnerAsync(
                """
                INSERT INTO geo.address_usage (day, operation, provider, count)
                VALUES (current_date, 'Suggest', 'google', 5), (current_date, 'Suggest', 'georef', 20000),
                       (current_date + 1, 'Suggest', 'google', 5), (current_date + 1, 'Suggest', 'georef', 20000),
                       (current_date - 1, 'Suggest', 'google', 5), (current_date - 1, 'Suggest', 'georef', 20000)
                """
            );

        var suggested = await PostAsync("v1/countries/AR/address-suggestions", new { text = Typed });

        await Assert.That(suggested.GetProperty("suggestions").GetArrayLength()).IsEqualTo(0);
        await Assert.That(suggested.GetProperty("reason").GetString()).IsEqualTo(reason);
    }

    [Test]
    public async Task SuggestionOfAProviderThatIsDown_IsNotGivenToAnother_AndAnUnknownOneSaysSo()
    {
        var unknown = await PostAsync("v1/countries/AR/address-resolutions", new { suggestion = "google:ChIJ-gone" });
        await Assert.That(unknown.GetProperty("address").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(unknown.GetProperty("reason").GetString()).IsEqualTo("suggestionUnknown");

        app.AddressProviders.GoogleIsDown = true;
        var down = await PostAsync(
            "v1/countries/AR/address-resolutions",
            new { suggestion = $"google:{AddressServers.Place}" }
        );

        await Assert.That(down.GetProperty("reason").GetString()).IsEqualTo("providerUnavailable");
        await Assert.That(app.AddressProviders.Calls.Any(call => call.IsTo("georef.test"))).IsFalse();

        var stranger = await PostAsync("v1/countries/AR/address-resolutions", new { suggestion = "nobody:123" });
        await Assert.That(stranger.GetProperty("reason").GetString()).IsEqualTo("suggestionUnknown");
    }

    [Test]
    [Arguments("google:../../v1/places:autocomplete")]
    [Arguments("google:ChIJ 1234?key=1")]
    [Arguments("georef:not-a-reference")]
    [Arguments("georef:WyJBViBDT1JSSUVOVEVTIDEyMzQiLCI4MjA4NDI3MCBvciAxIl0")]
    public async Task ReferenceNoProviderCouldHaveGiven_IsUnknown_CallsNobody_AndTakesNothingFromTheCap(string made)
    {
        var answer = await PostAsync("v1/countries/AR/address-resolutions", new { suggestion = made });

        await Assert.That(answer.GetProperty("address").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(answer.GetProperty("reason").GetString()).IsEqualTo("suggestionUnknown");
        await Assert.That(app.AddressProviders.Calls.Count).IsEqualTo(0);
        await Assert.That(await app.ScalarAsOwnerAsync<long>("SELECT count(*) FROM geo.address_usage")).IsEqualTo(0);
    }

    [Test]
    public async Task ProviderThatRefuses_OrAnswersTooMuch_HandsOver_AndTheRefusalIsLoggedByItsStatus()
    {
        app.Logs.Listen();
        try
        {
            app.AddressProviders.GoogleRefuses = true;
            var refused = await PostAsync("v1/countries/AR/address-suggestions", new { text = Typed });
            var resolved = await PostAsync(
                "v1/countries/AR/address-resolutions",
                new { suggestion = $"google:{AddressServers.Place}" }
            );
            app.AddressProviders.GoogleRefuses = false;
            app.AddressProviders.GoogleIsHuge = true;
            var huge = await PostAsync("v1/countries/AR/address-suggestions", new { text = Typed });

            await Assert
                .That(refused.GetProperty("suggestions")[0].GetProperty("id").GetString()!)
                .StartsWith("georef:");
            await Assert.That(huge.GetProperty("suggestions")[0].GetProperty("id").GetString()!).StartsWith("georef:");

            // A refusal is the provider's fault, not the suggestion's: it is not told as an unknown suggestion.
            await Assert.That(resolved.GetProperty("reason").GetString()).IsEqualTo("providerUnavailable");
        }
        finally
        {
            app.Logs.Stop();
        }

        await Assert.That(app.Logs.Text).Contains("answered 400");
        await Assert.That(app.Logs.Text).Contains("TooLarge");
    }

    [Test]
    [Arguments("Córdoba", "Córdoba", "AR-14014010")]
    [Arguments("Ciudad Autónoma de Buenos Aires", "Ciudad Autónoma de Buenos Aires", "AR-02000010")]
    public async Task NameOfALocalityAndOfAPieceOfIt_IsTheWholeOne(string locality, string region, string expected)
    {
        // The catalogue has two places called Córdoba in that province: the city, and a piece of the city. And a
        // city that is its own province is a locality of that province.
        app.AddressProviders.GoogleResolvesIn = (locality, region, "AR");

        var resolved = await PostAsync(
            "v1/countries/AR/address-resolutions",
            new { suggestion = $"google:{AddressServers.Place}" }
        );

        var found = resolved.GetProperty("address").GetProperty("locality");
        await Assert.That(found.GetProperty("code").GetString()).IsEqualTo(expected);
        await Assert.That(found.GetProperty("partOf").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    [Arguments("Espartillar", "Buenos Aires")]
    [Arguments("Malvinas Argentinas", "Buenos Aires")]
    [Arguments("Rosario", "Córdoba")]
    [Arguments("Nowhere At All", "Santa Fe")]
    public async Task NameThatIsTwoLocalitiesOfItsProvince_OrNone_GivesTheAddressWithNoLocality(
        string locality,
        string region
    )
    {
        app.AddressProviders.GoogleResolvesIn = (locality, region, "AR");

        var resolved = await PostAsync(
            "v1/countries/AR/address-resolutions",
            new { suggestion = $"google:{AddressServers.Place}" }
        );

        var address = resolved.GetProperty("address");
        await Assert.That(address.GetProperty("locality").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(address.GetProperty("localityName").GetString()).IsEqualTo(locality);
        await Assert.That(address.GetProperty("street").GetString()).IsEqualTo("Avenida Corrientes");
    }

    [Test]
    public async Task PlaceOfAnotherCountry_IsNotTheSuggestionThatWasGiven()
    {
        app.AddressProviders.GoogleResolvesIn = ("Rosario", "Colonia", "UY");

        var resolved = await PostAsync(
            "v1/countries/AR/address-resolutions",
            new { suggestion = $"google:{AddressServers.Place}" }
        );

        await Assert.That(resolved.GetProperty("address").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(resolved.GetProperty("reason").GetString()).IsEqualTo("suggestionUnknown");
    }

    [Test]
    [Arguments("address-suggestions", "XX")]
    [Arguments("address-resolutions", "XX")]
    [Arguments("address-suggestions", "ARG")]
    [Arguments("address-resolutions", "A1")]
    public async Task CountryTheCatalogueDoesNotHave_IsNotFound_AsUnderAnyRouteOfACountry(string route, string country)
    {
        using var client = app.Http();
        object body = string.Equals(route, "address-suggestions", StringComparison.Ordinal)
            ? new { text = Typed }
            : new { suggestion = $"google:{AddressServers.Place}" };
        using var response = await client.PostAsJsonAsync(
            new Uri($"v1/countries/{country}/{route}", UriKind.Relative),
            body
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains("geo.country.not_found");
        await Assert.That(app.AddressProviders.Calls.Count).IsEqualTo(0);
    }

    [Test]
    public async Task CapOfResolutionsReached_SaysSo_AndTheProviderIsNotCalled()
    {
        await app.ExecuteAsOwnerAsync(
            """
            INSERT INTO geo.address_usage (day, operation, provider, count)
            VALUES (current_date, 'Resolve', 'google', 5), (current_date + 1, 'Resolve', 'google', 5),
                   (current_date - 1, 'Resolve', 'google', 5)
            """
        );

        var resolved = await PostAsync(
            "v1/countries/AR/address-resolutions",
            new { suggestion = $"google:{AddressServers.Place}" }
        );

        await Assert.That(resolved.GetProperty("address").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(resolved.GetProperty("reason").GetString()).IsEqualTo("capReached");
        await Assert.That(app.AddressProviders.Calls.Count).IsEqualTo(0);
    }

    [Test]
    public async Task RequestsAtOnce_NeverTakeMoreThanTheCap()
    {
        var all = await Task.WhenAll(
            Enumerable.Range(0, 24).Select(_ => PostAsync("v1/countries/AR/address-suggestions", new { text = Typed }))
        );

        await Assert.That(all.Count(one => one.GetProperty("suggestions").GetArrayLength() == 1)).IsEqualTo(24);
        await Assert.That(app.AddressProviders.Calls.Count(call => call.IsTo("google.test"))).IsEqualTo(5);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<int>(
                    "SELECT count FROM geo.address_usage WHERE provider = 'google' AND operation = 'Suggest'"
                )
            )
            .IsEqualTo(5);
    }

    [Test]
    public async Task Language_IsTheOneTheRequestAsksFor_NotTheOneOfTheServer()
    {
        using var client = app.Http();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US");
        using var response = await client.PostAsJsonAsync(
            new Uri("v1/countries/AR/address-suggestions", UriKind.Relative),
            new { text = Typed }
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        using var asked = JsonDocument.Parse(app.AddressProviders.Calls[0].Body);
        await Assert.That(asked.RootElement.GetProperty("languageCode").GetString()).IsEqualTo("en");
    }

    [Test]
    [Arguments("")]
    [Arguments("[]")]
    [Arguments("""{ "suggestions": 3 }""")]
    [Arguments("""{ "suggestions": { "placePrediction": {} } }""")]
    public async Task AnswerThatIsNotAListOfSuggestions_IsNotTakenForNone_AndTheNextProviderIsAsked(string said)
    {
        app.AddressProviders.GoogleSays = said;

        var suggested = await PostAsync("v1/countries/AR/address-suggestions", new { text = Typed });

        // A 200 that is not what the provider answers is the provider failing, not a text nothing matches.
        await Assert.That(suggested.GetProperty("suggestions")[0].GetProperty("id").GetString()!).StartsWith("georef:");
    }

    [Test]
    [Arguments("{}")]
    [Arguments("""{ "resultados": [] }""")]
    [Arguments("""{ "resultados": [{ "cantidad": 0 }] }""")]
    [Arguments("""{ "resultados": [{ "direcciones": "none" }] }""")]
    public async Task AnswerOfTheLastProviderThatIsNotAListOfAddresses_SaysTheProviderIsOutOfReach(string said)
    {
        app.AddressProviders.GoogleIsDown = true;
        app.AddressProviders.GeorefSays = said;

        var suggested = await PostAsync("v1/countries/AR/address-suggestions", new { text = Typed });

        await Assert.That(suggested.GetProperty("suggestions").GetArrayLength()).IsEqualTo(0);
        await Assert.That(suggested.GetProperty("reason").GetString()).IsEqualTo("providerUnavailable");
    }

    [Test]
    public async Task TextNothingMatches_AnswersNoSuggestions_AndNoReason()
    {
        var nothing = await PostAsync("v1/countries/AR/address-suggestions", new { text = "zzz nowhere 1" });
        await Assert.That(nothing.GetProperty("suggestions").GetArrayLength()).IsEqualTo(0);
        await Assert.That(nothing.GetProperty("reason").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(app.AddressProviders.Calls.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments("v1/countries/AR/address-suggestions", "ab", null, "geo.addresses.text_invalid")]
    [Arguments("v1/countries/AR/address-suggestions", null, null, "geo.addresses.text_invalid")]
    [Arguments("v1/countries/AR/address-resolutions", null, null, "geo.addresses.suggestion_invalid")]
    [Arguments(
        "v1/countries/AR/address-suggestions",
        "Av Corrientes 1234",
        "not a session!",
        "geo.addresses.session_invalid"
    )]
    [Arguments("v1/countries/AR/address-resolutions", "no-provider", null, "geo.addresses.suggestion_invalid")]
    public async Task RequestThatIsNotOne_IsRefused_BeforeAnyProviderIsCalled(
        string route,
        string? value,
        string? session,
        string code
    )
    {
        using var client = app.Http();

        object body = route.EndsWith("address-suggestions", StringComparison.Ordinal)
            ? new { text = value, session }
            : new { suggestion = value };

        using var response = await client.PostAsJsonAsync(new Uri(route, UriKind.Relative), body);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains(code);
        await Assert.That(app.AddressProviders.Calls.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments("v1/countries/AR/address-suggestions", "text", "geo.addresses.text_invalid")]
    [Arguments("v1/countries/AR/address-resolutions", "suggestion", "geo.addresses.suggestion_invalid")]
    public async Task RequiredFieldThatIsNotSent_IsRefused_AndNamed(string route, string field, string code)
    {
        using var client = app.Http();

        using var response = await client.PostAsJsonAsync(new Uri(route, UriKind.Relative), new { });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadAsStringAsync();
        await Assert.That(problem).Contains($"\"{field}\"");
        await Assert.That(problem).Contains(code);
        await Assert.That(app.AddressProviders.Calls.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments("v1/countries/AR/address-suggestions", "text", "Av Corrientes 1234", "country")]
    [Arguments("v1/countries/AR/address-resolutions", "suggestion", "google:1", "language")]
    public async Task FieldThatIsNotOneOfTheRequest_IsRefused_AndNamed_BeforeAnyProviderIsCalled(
        string route,
        string asked,
        string value,
        string field
    )
    {
        using var client = app.Http();
        var body = new Dictionary<string, string>(StringComparer.Ordinal) { [asked] = value, [field] = "BR" };

        using var response = await client.PostAsJsonAsync(new Uri(route, UriKind.Relative), body);

        // The country is the one of the path. A field nobody reads would let a client believe it asked for
        // something else, so the answer says which field it is.
        var answer = await response.Content.ReadAsStringAsync();
        using var problem = JsonDocument.Parse(answer);
        var error = problem.RootElement.GetProperty("errors").EnumerateArray().Single();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(error.GetProperty("field").GetString()).IsEqualTo(field);
        await Assert.That(error.GetProperty("code").GetString()).IsEqualTo("platform.request.field_unreadable");

        // Nothing of how the request is written inside: no type, no namespace.
        await Assert.That(answer).DoesNotContain("Request");
        await Assert.That(answer).DoesNotContain("Frappe.");
        await Assert.That(app.AddressProviders.Calls.Count).IsEqualTo(0);
    }

    // Alone in its app: what another test asks for at the same time would be heard as well, and a search for a
    // town is a town in a log.
    [Test]
    [NotInParallel]
    public async Task NothingOfAnAddress_NorTheKey_IsLogged_WhateverTheProvidersDo()
    {
        app.Logs.Listen();
        try
        {
            await PostAsync("v1/countries/AR/address-suggestions", new { text = Typed, session = "form-1" });
            await PostAsync(
                "v1/countries/AR/address-resolutions",
                new { suggestion = $"google:{AddressServers.Place}" }
            );
            app.AddressProviders.GoogleIsDown = true;
            var fallback = await PostAsync("v1/countries/AR/address-suggestions", new { text = Typed });
            var id = fallback.GetProperty("suggestions")[0].GetProperty("id").GetString();
            await PostAsync("v1/countries/AR/address-resolutions", new { suggestion = id });
            app.AddressProviders.GeorefIsDown = true;
            await PostAsync("v1/countries/AR/address-suggestions", new { text = Typed });
        }
        finally
        {
            app.Logs.Stop();
        }

        // Every level and every category was listened to: the HTTP clients, the resilience handler, the host.
        var logged = app.Logs.Text;
        await Assert.That(app.Logs.Count).IsGreaterThan(20);
        await Assert.That(logged).Contains("answered 503");
        await Assert.That(logged).Contains("address-suggestions");

        // What the HTTP clients say of each call was heard too: it is where a text in a URL would show.
        await Assert.That(logged).Contains("places:autocomplete");
        await Assert.That(logged).Contains("georef.test");

        // The id of a place stands for an address: its call is logged by the shape of its path, not by the id.
        await Assert.That(logged).Contains("v4/geocode/places/{place}");
        await Assert.That(logged).DoesNotContain(AddressServers.Place);
        await Assert.That(logged.Contains("orrientes", StringComparison.OrdinalIgnoreCase)).IsFalse();
        await Assert.That(logged).DoesNotContain(AddressServers.Key);
        await Assert.That(logged.Contains("rosario", StringComparison.OrdinalIgnoreCase)).IsFalse();
    }

    [Test]
    public async Task NothingOfAnAddress_IsKept()
    {
        await PostAsync("v1/countries/AR/address-suggestions", new { text = Typed });
        await PostAsync("v1/countries/AR/address-resolutions", new { suggestion = $"google:{AddressServers.Place}" });

        // The only table the two requests write holds a day, an operation, a provider and a number.
        var kept = await app.ScalarAsOwnerAsync<string>(
            "SELECT string_agg(to_jsonb(usage)::text, ' ') FROM geo.address_usage AS usage"
        );
        await Assert.That(kept!).DoesNotContain("orrientes");
        await Assert.That(kept).DoesNotContain(AddressServers.Place);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    "SELECT count(*) FROM information_schema.columns WHERE table_schema = 'geo' AND table_name = 'address_usage'"
                )
            )
            .IsEqualTo(4);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    "SELECT count(*) FROM geo.outbox_messages WHERE payload::text LIKE '%orrientes%'"
                )
            )
            .IsEqualTo(0);
    }

    private async Task<JsonElement> PostAsync(string route, object body)
    {
        using var client = app.Http();
        using var response = await client.PostAsJsonAsync(new Uri(route, UriKind.Relative), body);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
