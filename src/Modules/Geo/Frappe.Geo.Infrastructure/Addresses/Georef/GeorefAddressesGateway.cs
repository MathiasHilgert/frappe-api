using System.Globalization;
using System.Net;
using System.Text.Json;
using Frappe.Geo.Application.Addresses;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Frappe.Geo.Infrastructure.Addresses.Georef;

/// <summary>
/// Normalises an address with Georef. It is asked with a POST, the form Georef has for several queries at once, so the
/// text travels in a body and never in a URL. Georef places an address once it has a number: a street alone has no
/// coordinates and is not suggested.
/// </summary>
internal sealed class GeorefAddressesGateway(
    HttpClient client,
    IOptions<GeorefAddressesOptions> options,
    ILogger<GeorefAddressesGateway> logger
) : IGeorefAddresses
{
    public const string ProviderName = "georef";

    /// <summary>
    /// Georef is the service of one government and knows the addresses of its country alone. Named by another
    /// country, it is out of reach: it would answer with addresses of this one.
    /// </summary>
    private const string Country = "AR";

    public string Name => ProviderName;

    public bool IsReady => true;

    public int? DailyCap => options.Value.DailyCap;

    public string? Attribution => "Georef, datos.gob.ar (CC BY 4.0)";

    public bool Gives(string reference) => GeorefReference.Parse(reference) is not null;

    public async Task<ProviderAnswer<IReadOnlyList<ProviderSuggestion>>> SuggestAsync(
        AddressSearch search,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(search);
        if (!string.Equals(search.Country.Value, Country, StringComparison.Ordinal))
            return ProviderAnswer<IReadOnlyList<ProviderSuggestion>>.Unavailable;

        Dictionary<string, object> query = new(StringComparer.Ordinal)
        {
            ["direccion"] = search.Text,
            ["max"] = options.Value.MostSuggestions,
        };
        var found = await AskAsync(query, cancellationToken);
        if (found is null)
            return ProviderAnswer<IReadOnlyList<ProviderSuggestion>>.Unavailable;

        List<ProviderSuggestion> suggestions = [];
        foreach (var address in found)
        {
            var line = $"{address.Street} {address.Number}";
            var reference = new GeorefReference(line, address.LocalityCode!).ToString();

            // The reference is what is resolved: two answers with the same one are the same address.
            // And one that could not be resolved later is not given.
            if (
                Gives(reference)
                && suggestions.All(one => !string.Equals(one.Reference, reference, StringComparison.Ordinal))
            )
                suggestions.Add(new(reference, address.Text, line, Place(address)));
        }

        return ProviderAnswer<IReadOnlyList<ProviderSuggestion>>.Of(suggestions);
    }

    public async Task<ProviderAnswer<ProviderAddress>> ResolveAsync(
        AddressSearch search,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(search);
        if (!string.Equals(search.Country.Value, Country, StringComparison.Ordinal))
            return ProviderAnswer<ProviderAddress>.Unavailable;

        if (GeorefReference.Parse(search.Text) is not { } reference)
            return ProviderAnswer<ProviderAddress>.Unknown;

        Dictionary<string, object> query = new(StringComparer.Ordinal)
        {
            ["direccion"] = reference.Address,
            ["localidad_censal"] = reference.Locality,
            ["max"] = 1,
        };
        var found = await AskAsync(query, cancellationToken);
        if (found is null)
            return ProviderAnswer<ProviderAddress>.Unavailable;

        return found.Count == 0
            ? ProviderAnswer<ProviderAddress>.Unknown
            : ProviderAnswer<ProviderAddress>.Of(found[0]);
    }

    private static ProviderAddress? Read(JsonElement address)
    {
        var place = ProviderCall.Object(address, "ubicacion");
        var locality = ProviderCall.Object(address, "localidad_censal");
        if (
            ProviderCall.Degrees(place, "lat", 90) is not { } latitude
            || ProviderCall.Degrees(place, "lon", 180) is not { } longitude
            || ProviderCall.Number(ProviderCall.Object(address, "altura"), "valor") is not { } number
            || ProviderCall.Text(ProviderCall.Object(address, "calle"), "nombre") is not { Length: > 0 } street
            || ProviderCall.Text(locality, "id") is not { Length: > 0 } code
        )
            return null;

        var town = ProviderCall.Text(locality, "nombre");
        var region = ProviderCall.Text(ProviderCall.Object(address, "provincia"), "nombre");
        var line = $"{street} {number.ToString("0", CultureInfo.InvariantCulture)}";
        var where = Place(town, region);
        return new(
            where is null ? line : $"{line}, {where}",
            street,
            number.ToString("0", CultureInfo.InvariantCulture),
            PostalCode: null,
            latitude,
            longitude,
            code,
            town,
            region
        );
    }

    // Georef's own one-line form names the department; a person looks for the town, so the line is written here,
    // the same for a suggestion and for the address it becomes. A city that is its own province is named once.
    private static string? Place(string? town, string? region)
    {
        var place = string.Join(", ", new[] { town, region }.OfType<string>().Distinct(StringComparer.Ordinal));
        return place.Length == 0 ? null : place;
    }

    private static string? Place(ProviderAddress address) => Place(address.LocalityName, address.RegionName);

    // The addresses of one query that have a number, a place on the map and a locality; none when Georef is out of
    // reach or answers something else.
    private async Task<List<ProviderAddress>?> AskAsync(
        Dictionary<string, object> query,
        CancellationToken cancellationToken
    )
    {
        using HttpRequestMessage request = new(HttpMethod.Post, "direcciones");
        request.Content = JsonContent.Create(
            new Dictionary<string, object>(StringComparer.Ordinal) { ["direcciones"] = new[] { query } }
        );
        var answer = await ProviderCall.SendAsync(client, request, options.Value.Timeout, logger, cancellationToken);
        using var document = answer?.Body;
        if (answer is not { Status: HttpStatusCode.OK } || document is null)
            return null;

        // One query was sent, so one result with its list is the answer; anything else is Georef answering something
        // else, which is not the same as finding nothing.
        var result = ProviderCall.Items(document.RootElement, "resultados").FirstOrDefault();
        if (
            result.ValueKind != JsonValueKind.Object
            || !result.TryGetProperty("direcciones", out var addresses)
            || addresses.ValueKind != JsonValueKind.Array
        )
            return null;

        return [.. addresses.EnumerateArray().Select(Read).OfType<ProviderAddress>()];
    }
}
