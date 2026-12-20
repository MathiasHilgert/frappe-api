using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Frappe.Geo.IntegrationTests;

/// <summary>
/// The two address providers, as tests want them. Each answers in the shape its documentation gives: Google with
/// Places API (New) autocomplete and Geocoding API v4, Georef with its POST form of several queries. The two
/// errors of Google are the ones the real service gave on 2026-12-18: to a place id it does not know, and to a key
/// it does not take. Every request is kept, so a test can say what left the platform and how.
/// </summary>
internal sealed class AddressServers
{
    public const string Google = "https://google.test/";
    public const string Geocoding = "https://geocoding.test/";
    public const string Georef = "https://georef.test/api/";
    public const string Key = "key-of-the-tests";

    /// <summary>The place Google suggests and resolves: an address in Rosario, the one of Santa Fe.</summary>
    public const string Place = "ChIJ-place-1234";

    private static readonly (string Locality, string Region, string Country) Rosario = ("Rosario", "Santa Fe", "AR");

    private readonly ConcurrentQueue<Call> _calls = new();

    /// <summary>Whether Google answers 503 to everything.</summary>
    public bool GoogleIsDown { get; set; }

    /// <summary>Whether Georef answers 503 to everything.</summary>
    public bool GeorefIsDown { get; set; }

    /// <summary>Whether Google refuses everything with the 400 it gives a key it does not take.</summary>
    public bool GoogleRefuses { get; set; }

    /// <summary>Whether Google answers more than a handful of addresses could ever weigh.</summary>
    public bool GoogleIsHuge { get; set; }

    /// <summary>The locality, the province and the country Google resolves its place in.</summary>
    public (string Locality, string Region, string Country) GoogleResolvesIn { get; set; } = Rosario;

    /// <summary>Whether Google never answers: the request waits until it is given up.</summary>
    public bool GoogleHangs { get; set; }

    /// <summary>What Google answers a text with, under a 200, in place of its suggestions.</summary>
    public string? GoogleSays { get; set; }

    /// <summary>What Georef answers with, under a 200, in place of its addresses.</summary>
    public string? GeorefSays { get; set; }

    public IReadOnlyList<Call> Calls => [.. _calls];

    public void Reset()
    {
        GoogleIsDown = false;
        GeorefIsDown = false;
        GoogleHangs = false;
        GoogleResolvesIn = Rosario;
        GoogleRefuses = false;
        GoogleIsHuge = false;
        GoogleSays = null;
        GeorefSays = null;
        _calls.Clear();
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Autocomplete(Call call)
    {
        using var body = JsonDocument.Parse(call.Body);
        var input = body.RootElement.GetProperty("input").GetString()!;
        if (input.StartsWith("zzz", StringComparison.Ordinal))
            return Json("{}");

        return Json(
            $$"""
            {
              "suggestions": [
                {
                  "placePrediction": {
                    "place": "places/{{Place}}",
                    "placeId": "{{Place}}",
                    "text": { "text": "Av. Corrientes 1234, Rosario, Santa Fe, Argentina" },
                    "structuredFormat": {
                      "mainText": { "text": "Av. Corrientes 1234" },
                      "secondaryText": { "text": "Rosario, Santa Fe, Argentina" }
                    },
                    "types": ["street_address"]
                  }
                },
                { "queryPrediction": { "text": { "text": "something that is not a place" } } }
              ]
            }
            """
        );
    }

    private static HttpResponseMessage Geocode(Call call, (string Locality, string Region, string Country) place)
    {
        var (locality, region, country) = place;
        if (!call.Path.Contains(Place, StringComparison.Ordinal))
            return Json(
                """
                {
                  "error": {
                    "code": 400,
                    "message": "Invalid argument at place: Invalid Place ID: 'made-up'",
                    "status": "INVALID_ARGUMENT"
                  }
                }
                """,
                HttpStatusCode.BadRequest
            );

        return Json(
            $$"""
            {
              "placeId": "ChIJ-place-1234",
              "location": { "latitude": -32.9511, "longitude": -60.6437 },
              "formattedAddress": "Av. Corrientes 1234, S2000 Rosario, Santa Fe, Argentina",
              "addressComponents": [
                { "longText": "1234", "shortText": "1234", "types": ["street_number"] },
                { "longText": "Avenida Corrientes", "shortText": "Av. Corrientes", "types": ["route"] },
                { "longText": "{{locality}}", "shortText": "{{locality}}", "types": ["locality", "political"] },
                { "longText": "{{region}}", "shortText": "{{region}}", "types": ["administrative_area_level_1", "political"] },
                { "longText": "Somewhere", "shortText": "{{country}}", "types": ["country", "political"] },
                { "longText": "S2000", "shortText": "S2000", "types": ["postal_code"] }
              ]
            }
            """
        );
    }

    private static HttpResponseMessage Addresses(Call call)
    {
        using var body = JsonDocument.Parse(call.Body);
        var query = body.RootElement.GetProperty("direcciones")[0];
        var text = query.GetProperty("direccion").GetString()!;
        if (text.StartsWith("zzz", StringComparison.Ordinal))
            return Json("""{ "resultados": [{ "cantidad": 0, "direcciones": [], "inicio": 0, "total": 0 }] }""");

        const string rosario = """
            {
              "altura": { "unidad": null, "valor": 1234 },
              "calle": { "categoria": "AV", "id": "8208427000780", "nombre": "AV CORRIENTES" },
              "departamento": { "id": "82084", "nombre": "Rosario" },
              "localidad_censal": { "id": "82084270", "nombre": "Rosario" },
              "nomenclatura": "AV CORRIENTES 1234, Depto Rosario, Santa Fe",
              "piso": null,
              "provincia": { "id": "82", "nombre": "Santa Fe" },
              "ubicacion": { "lat": -32.95119476375175, "lon": -60.64374557005281 }
            }
            """;
        const string street = """
            {
              "altura": { "unidad": null, "valor": null },
              "calle": { "categoria": "AV", "id": "1402125000190", "nombre": "AV CORRIENTES" },
              "localidad_censal": { "id": "14021250", "nombre": "Salsipuedes" },
              "nomenclatura": "AV CORRIENTES, Colón, Córdoba",
              "provincia": { "id": "14", "nombre": "Córdoba" },
              "ubicacion": { "lat": null, "lon": null }
            }
            """;
        // A resolution asks for one address in one locality: any other finds nothing.
        if (
            query.TryGetProperty("localidad_censal", out var locality)
            && !(
                string.Equals(locality.GetString(), "82084270", StringComparison.Ordinal)
                && string.Equals(text, "AV CORRIENTES 1234", StringComparison.Ordinal)
            )
        )
            return Json("""{ "resultados": [{ "cantidad": 0, "direcciones": [], "inicio": 0, "total": 0 }] }""");

        var found = query.TryGetProperty("localidad_censal", out _) ? rosario : $"{rosario}, {rosario}, {street}";
        return Json($$"""{ "resultados": [{ "cantidad": 3, "direcciones": [{{found}}], "inicio": 0, "total": 3 }] }""");
    }

    /// <summary>The 400 Google gives a key it does not take.</summary>
    private static HttpResponseMessage Refusal() =>
        Json(
            """
            {
              "error": {
                "code": 400,
                "message": "API key not valid. Please pass a valid API key.",
                "status": "INVALID_ARGUMENT",
                "details": [
                  {
                    "@type": "type.googleapis.com/google.rpc.ErrorInfo",
                    "reason": "API_KEY_INVALID",
                    "domain": "googleapis.com"
                  }
                ]
              }
            }
            """,
            HttpStatusCode.BadRequest
        );

    /// <summary>A request that left the platform.</summary>
    /// <param name="Method">Its method.</param>
    /// <param name="Host">The host it went to.</param>
    /// <param name="Path">Its path and query.</param>
    /// <param name="Body">Its body.</param>
    /// <param name="Key">The key it carried in the header of Google, if any.</param>
    internal sealed record Call(string Method, string Host, string Path, string Body, string? Key)
    {
        public bool IsTo(string host) => string.Equals(Host, host, StringComparison.Ordinal);

        public bool Is(string method, string path) =>
            string.Equals(Method, method, StringComparison.Ordinal)
            && string.Equals(Path, path, StringComparison.Ordinal);
    }

    internal sealed class Wire(AddressServers servers) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            var key = request.Headers.TryGetValues("X-Goog-Api-Key", out var keys) ? keys.Single() : null;
            Call call = new(
                request.Method.Method,
                request.RequestUri!.Host,
                request.RequestUri.PathAndQuery,
                body,
                key
            );

            // The health check of a gateway asks for the root: it is not a call a test counts.
            if (request.Method == HttpMethod.Get && request.RequestUri.AbsolutePath is "/" or "/api/")
                return new(HttpStatusCode.NotFound);

            servers._calls.Enqueue(call);
            var isGoogle = call.Host is "google.test" or "geocoding.test";
            if (isGoogle && servers.GoogleHangs)
                await new TaskCompletionSource<bool>().Task.WaitAsync(cancellationToken);

            if (isGoogle ? servers.GoogleIsDown : servers.GeorefIsDown)
                return new(HttpStatusCode.ServiceUnavailable);

            if (isGoogle && servers.GoogleRefuses)
                return Refusal();

            if (isGoogle && servers.GoogleIsHuge)
                return Json($$"""{ "suggestions": [], "padding": "{{new string('x', 600 * 1024)}}" }""");

            if ((isGoogle ? servers.GoogleSays : servers.GeorefSays) is { } said)
                return Json(said);

            return call.Host switch
            {
                "google.test" when call.Is("POST", "/v1/places:autocomplete") => Autocomplete(call),
                "geocoding.test" when call.Path.StartsWith("/v4/geocode/places/", StringComparison.Ordinal) => Geocode(
                    call,
                    servers.GoogleResolvesIn
                ),
                "georef.test" when call.Is("POST", "/api/direcciones") => Addresses(call),
                _ => new(HttpStatusCode.NotFound),
            };
        }
    }
}
