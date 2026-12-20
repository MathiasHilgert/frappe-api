using System.Net;
using System.Text.Json;
using Frappe.Geo.Application.Addresses;
using Frappe.Platform.Dependencies;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Frappe.Geo.Infrastructure.Addresses.Google;

/// <summary>
/// Suggests with Places API (New) autocomplete and resolves with Geocoding API v4, by place id. The key travels in a
/// header and the text in a body, so neither is part of a URL. What does travel in a URL is the id Google gives a
/// place, and only when it has the shape of one. The session groups the suggestions one form asks for; the
/// Geocoding API takes none.
/// </summary>
internal sealed class GoogleAddressesGateway(
    HttpClient client,
    IOptions<GoogleAddressesOptions> options,
    ILogger<GoogleAddressesGateway> logger
) : IGoogleAddresses
{
    public const string ProviderName = "google";

    private const string KeyHeader = "X-Goog-Api-Key";

    private const string FieldsHeader = "X-Goog-FieldMask";

    private const string SuggestionFields =
        "suggestions.placePrediction.placeId,suggestions.placePrediction.text.text,"
        + "suggestions.placePrediction.structuredFormat.mainText.text,"
        + "suggestions.placePrediction.structuredFormat.secondaryText.text";

    private const int LongestPlaceId = 300;
    private const string CountryPart = "country";
    private const string AddressFields = "placeId,location,formattedAddress,addressComponents";

    public string Name => ProviderName;

    public bool IsReady => !string.IsNullOrWhiteSpace(options.Value.ApiKey);

    public int? DailyCap => options.Value.DailyCap;

    public string? Attribution => "Powered by Google";

    /// <summary>A place id is letters, digits, hyphens and underscores. Anything else is not put in a URL.</summary>
    public bool Gives(string reference) =>
        reference is { Length: > 0 and <= LongestPlaceId }
        && reference.All(letter => char.IsAsciiLetterOrDigit(letter) || letter is '-' or '_');

    public async Task<ProviderAnswer<IReadOnlyList<ProviderSuggestion>>> SuggestAsync(
        AddressSearch search,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(search);
        Dictionary<string, object> body = new(StringComparer.Ordinal)
        {
            ["input"] = search.Text,
            ["includedRegionCodes"] = new[] { search.Country.Value },
            ["languageCode"] = search.Language,
        };
        if (search.Session is not null)
            body["sessionToken"] = search.Session;

        using HttpRequestMessage request = new(HttpMethod.Post, "v1/places:autocomplete");
        request.Content = JsonContent.Create(body);
        request.Headers.Add(KeyHeader, options.Value.ApiKey);
        request.Headers.Add(FieldsHeader, SuggestionFields);
        var answer = await ProviderCall.SendAsync(client, request, options.Value.Timeout, logger, cancellationToken);
        if (answer is not { Status: HttpStatusCode.OK } ok)
        {
            answer?.Body?.Dispose();
            return ProviderAnswer<IReadOnlyList<ProviderSuggestion>>.Unavailable;
        }

        // Google answers a text nothing matches with an empty object. Anything that is not an object, or whose
        // suggestions are not a list, is Google answering something else: the next provider is asked.
        using var document = ok.Body;
        if (
            document is not { RootElement.ValueKind: JsonValueKind.Object }
            || (
                document.RootElement.TryGetProperty("suggestions", out var listed)
                && listed.ValueKind != JsonValueKind.Array
            )
        )
            return ProviderAnswer<IReadOnlyList<ProviderSuggestion>>.Unavailable;

        List<ProviderSuggestion> suggestions = [];
        foreach (var item in ProviderCall.Items(document.RootElement, "suggestions"))
        {
            var place = ProviderCall.Object(item, "placePrediction");
            var format = ProviderCall.Object(place, "structuredFormat");
            if (
                // A suggestion that could not be resolved later is not given.
                ProviderCall.Text(place, "placeId")
                    is { Length: > 0 } id
                && Gives(id)
                && ProviderCall.Text(ProviderCall.Object(place, "text"), "text") is { Length: > 0 } text
            )
                suggestions.Add(
                    new(
                        id,
                        text,
                        ProviderCall.Text(ProviderCall.Object(format, "mainText"), "text"),
                        ProviderCall.Text(ProviderCall.Object(format, "secondaryText"), "text")
                    )
                );
        }

        return ProviderAnswer<IReadOnlyList<ProviderSuggestion>>.Of(suggestions);
    }

    public async Task<ProviderAnswer<ProviderAddress>> ResolveAsync(
        AddressSearch search,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(search);
        if (!Gives(search.Text))
            return ProviderAnswer<ProviderAddress>.Unknown;

        var place = Uri.EscapeDataString(search.Text);
        var language = Uri.EscapeDataString(search.Language);
        Uri address = new(options.Value.GeocodingAddress!, $"v4/geocode/places/{place}?languageCode={language}");
        using HttpRequestMessage request = new(HttpMethod.Get, address);

        // The id of a place stands for an address. Google takes it in the path and nowhere else, so it travels
        // there, and neither a log nor a trace of ours keeps it.
        request.RecordedAs("v4/geocode/places/{place}");
        request.Headers.Add(KeyHeader, options.Value.ApiKey);
        request.Headers.Add(FieldsHeader, AddressFields);
        var answer = await ProviderCall.SendAsync(
            client,
            request,
            options.Value.Timeout,
            logger,
            cancellationToken,
            IsAnUnknownPlace
        );
        using var document = answer?.Body;

        // A 400 that came with its body is the one Google gives for a place id it does not know.
        if (
            answer is { Status: HttpStatusCode.NotFound }
            || (answer is { Status: HttpStatusCode.BadRequest } && document is not null)
        )
            return ProviderAnswer<ProviderAddress>.Unknown;

        if (answer is not { Status: HttpStatusCode.OK } || document is null)
            return ProviderAnswer<ProviderAddress>.Unavailable;

        return Read(document.RootElement, search.Country.Value) is { } found
            ? ProviderAnswer<ProviderAddress>.Of(found)
            : ProviderAnswer<ProviderAddress>.Unknown;
    }

    /// <summary>
    /// Google answers 400 to a place id it does not know, and 400 too to a key it does not take. The second one
    /// carries a reason among its details; the first one carries none.
    /// </summary>
    private static bool IsAnUnknownPlace(HttpStatusCode status, JsonElement root) =>
        status == HttpStatusCode.BadRequest
        && ProviderCall.Object(root, "error").ValueKind == JsonValueKind.Object
        && !ProviderCall
            .Items(ProviderCall.Object(root, "error"), "details")
            .Any(detail => ProviderCall.Text(detail, "reason") is not null);

    private static ProviderAddress? Read(JsonElement root, string country)
    {
        var location = ProviderCall.Object(root, "location");
        if (
            ProviderCall.Degrees(location, "latitude", 90) is not { } latitude
            || ProviderCall.Degrees(location, "longitude", 180) is not { } longitude
            || ProviderCall.Text(root, "formattedAddress") is not { Length: > 0 } text
        )
            return null;

        Dictionary<string, string> parts = new(StringComparer.Ordinal);
        foreach (var component in ProviderCall.Items(root, "addressComponents"))
        {
            if (ProviderCall.Text(component, "longText") is not { } value)
                continue;

            foreach (var type in ProviderCall.Items(component, "types"))
            {
                if (type.ValueKind != JsonValueKind.String)
                    continue;

                // The country is compared by its code, which is the short text; the rest is read in full.
                var isCountry = string.Equals(type.GetString(), CountryPart, StringComparison.Ordinal);
                parts.TryAdd(type.GetString()!, isCountry ? ProviderCall.Text(component, "shortText") ?? value : value);
            }
        }

        // A place of another country is not the suggestion that was given for this one.
        if (
            parts.TryGetValue(CountryPart, out var code)
            && !string.Equals(code, country, StringComparison.OrdinalIgnoreCase)
        )
            return null;

        return new(
            text,
            parts.GetValueOrDefault("route"),
            parts.GetValueOrDefault("street_number"),
            parts.GetValueOrDefault("postal_code"),
            latitude,
            longitude,
            LocalityCode: null,
            parts.GetValueOrDefault("locality"),
            parts.GetValueOrDefault("administrative_area_level_1")
        );
    }
}
