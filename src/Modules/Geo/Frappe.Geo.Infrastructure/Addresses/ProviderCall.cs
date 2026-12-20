using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Frappe.Geo.Infrastructure.Addresses;

/// <summary>
/// One call to an address provider, within its time. What is asked and what is answered hold an address, so neither
/// is logged: a failure is told by its kind alone.
/// </summary>
internal static partial class ProviderCall
{
    /// <summary>An answer larger than this is not a handful of addresses.</summary>
    public const int MostBytes = 512 * 1024;

    /// <summary>
    /// The answer and its status, or none when the provider could not be reached in time. A status that is not a
    /// success comes with no body and is logged as a refusal, unless <paramref name="isAnAnswer"/> says the
    /// provider answers with it.
    /// </summary>
    public static async Task<(HttpStatusCode Status, JsonDocument? Body)?> SendAsync(
        HttpClient client,
        HttpRequestMessage request,
        TimeSpan timeout,
        ILogger logger,
        CancellationToken cancellationToken,
        Func<HttpStatusCode, JsonElement, bool>? isAnAnswer = null
    )
    {
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limited.CancelAfter(timeout);
        try
        {
            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                limited.Token
            );
            if (response.Content.Headers.ContentLength > MostBytes)
                return Failed(logger, Host(client, request), "TooLarge");

            var content = await ReadAtMostAsync(response.Content, limited.Token);
            if (content is null)
                return Failed(logger, Host(client, request), "TooLarge");

            // A provider that refuses (a key it does not take, a quota of its own) is not seen anywhere else. Its
            // body is read only to tell a refusal from an answer the provider gives with that status.
            if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.NotFound))
            {
                var said = isAnAnswer is null ? null : Lenient(content);
                if (said is not null && isAnAnswer!(response.StatusCode, said.RootElement))
                    return (response.StatusCode, said);

                said?.Dispose();
                Refused(logger, Host(client, request), (int)response.StatusCode);
                return (response.StatusCode, null);
            }

            return (response.StatusCode, content.Length == 0 ? null : JsonDocument.Parse(content));
        }
#pragma warning disable CA1031 // Whatever stops the call (the network, the time, an open circuit, a body that is not JSON) is the provider being out of reach.
        catch (Exception failure) when (!cancellationToken.IsCancellationRequested)
#pragma warning restore CA1031
        {
            // The caller did not give up, so a call that was cancelled is one that took longer than its time.
            var kind = failure is OperationCanceledException ? "Timeout" : failure.GetType().Name;
            return Failed(logger, Host(client, request), kind);
        }
    }

    /// <summary>The text of a property, when the element is an object that has it as text.</summary>
    public static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>A property that is an object, or an element of no kind when it is missing or something else.</summary>
    public static JsonElement Object(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Object
            ? value
            : default;

    /// <summary>The items of a property that is an array; none when it is missing or something else.</summary>
    public static IEnumerable<JsonElement> Items(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
            : [];

    /// <summary>A property that is a coordinate: a number no further from zero than <paramref name="most"/>.</summary>
    public static double? Degrees(JsonElement element, string name, double most) =>
        Number(element, name) is { } degrees && double.IsFinite(degrees) && Math.Abs(degrees) <= most ? degrees : null;

    /// <summary>A property that is a number.</summary>
    public static double? Number(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
            ? value.GetDouble()
            : null;

    private static (HttpStatusCode Status, JsonDocument? Body)? Failed(ILogger logger, string host, string kind)
    {
        Unavailable(logger, host, kind);
        return null;
    }

    // The host the request went to: one provider may be reached at more than one.
    private static string Host(HttpClient client, HttpRequestMessage request) =>
        (request.RequestUri is { IsAbsoluteUri: true } address ? address.Host : client.BaseAddress?.Host)
        ?? string.Empty;

    private static JsonDocument? Lenient(byte[] content)
    {
        try
        {
            return content.Length == 0 ? null : JsonDocument.Parse(content);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task<byte[]?> ReadAtMostAsync(HttpContent body, CancellationToken cancellationToken)
    {
        await using var stream = await body.ReadAsStreamAsync(cancellationToken);
        using var copy = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (copy.Length + read > MostBytes)
                return null;

            await copy.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return copy.ToArray();
    }

    [LoggerMessage(LogLevel.Warning, "The address provider at {Host} did not answer ({Kind})")]
    private static partial void Unavailable(ILogger logger, string host, string kind);

    [LoggerMessage(LogLevel.Warning, "The address provider at {Host} answered {Status}")]
    private static partial void Refused(ILogger logger, string host, int status);
}
