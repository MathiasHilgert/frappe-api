using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Frappe.Geo.Application.Ports;
using Frappe.Geo.Domain.Countries;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Frappe.Geo.Infrastructure.Holidays.Official;

/// <summary>
/// Reads a government's holiday file, a schema.org dataset of events. It asks with the entity tag of the last copy,
/// so an unchanged file costs an empty answer.
/// </summary>
internal sealed partial class OfficialHolidaysGateway(
    HttpClient client,
    IOptions<OfficialHolidaysOptions> options,
    OfficialFileCache cache,
    ILogger<OfficialHolidaysGateway> logger
) : IOfficialHolidays
{
    /// <summary>A file larger than this is not a year of holidays; real ones are a few kilobytes.</summary>
    public const int MostBytes = 1024 * 1024;

    public async Task<OfficialFetch> GetAsync(CountryCode country, int year, CancellationToken cancellationToken)
    {
        if (!options.Value.Paths.TryGetValue(country.Value, out var template))
            return OfficialFetch.NoSource;

        var path = template.Replace("{year}", year.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        var source = new Uri(client.BaseAddress!, path);
        byte[]? content;

        // One limit for the whole download: the client's own ends when the headers arrive, not the body.
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(options.Value.Timeout);
        try
        {
            content = await DownloadAsync(path, limit.Token);
        }
        catch (InvalidDataException)
        {
            return OfficialFetch.Unreadable(source.ToString(), $"it is larger than {MostBytes} bytes.");
        }
#pragma warning disable CA1031 // Whatever stops the download (the network, a timeout, an open circuit) is the source being out of reach.
        catch (Exception failure) when (!cancellationToken.IsCancellationRequested)
#pragma warning restore CA1031
        {
            Unavailable(logger, path, failure);
            return OfficialFetch.Unavailable;
        }

        if (content is null)
            return OfficialFetch.NotPublished;

        try
        {
            return OfficialFetch.Published(Read(source, content));
        }
        catch (Exception failure) when (failure is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return OfficialFetch.Unreadable(source.ToString(), "it is not a dataset of holidays.");
        }
    }

    private static OfficialFile Read(Uri source, byte[] content)
    {
        using var document = JsonDocument.Parse(content);
        var root = document.RootElement;

        // The names of a file are stored under the language it says it is in: no language is taken for granted.
        var language = root.GetProperty("inLanguage").GetString()
            ?? throw new InvalidOperationException("The file does not say its language.");
        var coverage = root.TryGetProperty("temporalCoverage", out var covered) ? covered.ToString() : null;
        List<OfficialLine> lines = [];
        foreach (var element in root.GetProperty("mainEntity").GetProperty("itemListElement").EnumerateArray())
        {
            var item = element.GetProperty("item");
            lines.Add(
                new(
                    DateOnly.TryParseExact(
                        Text(item, "startDate"),
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out var date
                    )
                        ? date
                        : null,
                    Text(item, "name") ?? string.Empty,
                    item.TryGetProperty("additionalProperty", out var type) ? Text(type, "value") : null
                )
            );
        }

        var version = $"sha256:{Convert.ToHexStringLower(SHA256.HashData(content))}";
        return new(coverage, source.ToString(), version, language, lines);
    }

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static async Task<byte[]> ReadAtMostAsync(HttpContent body, CancellationToken cancellationToken)
    {
        if (body.Headers.ContentLength > MostBytes)
            throw new InvalidDataException("The official file is too large.");

        await using var stream = await body.ReadAsStreamAsync(cancellationToken);
        using var copy = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (copy.Length + read > MostBytes)
                throw new InvalidDataException("The official file is too large.");

            await copy.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return copy.ToArray();
    }

    [LoggerMessage(LogLevel.Warning, "The official holiday file {Path} could not be read; what is stored stays")]
    private static partial void Unavailable(ILogger logger, string path, Exception failure);

    private async Task<byte[]?> DownloadAsync(string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        var known = cache.TryGet(path, out var copy);
        if (known)
            request.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Parse(copy.Tag));

        // Headers first, so a body larger than any holiday file is never held whole.
        using var response = await client.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken
        );
        if (response.StatusCode == HttpStatusCode.NotModified && known)
            return copy.Content;

        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        var content = await ReadAtMostAsync(response.Content, cancellationToken);
        if (response.Headers.ETag is { } entityTag)
            cache.Keep(path, entityTag.ToString(), content);

        return content;
    }
}
