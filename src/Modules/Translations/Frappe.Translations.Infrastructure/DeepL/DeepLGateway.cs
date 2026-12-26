using System.Collections.Frozen;
using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using Frappe.Platform.Domain;
using Frappe.Translations.Application.Ports;
using Frappe.Translations.Application.Texts;
using Frappe.Translations.Domain.Texts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Frappe.Translations.Infrastructure.DeepL;

/// <summary>
/// Translates with DeepL. The context goes as a short list in the language of the text, which is what gave the best
/// translations of a menu; it is not charged. What is asked and what is answered belong to a business, so neither is
/// logged: a failure is told by its status and by the number DeepL gives the call.
/// </summary>
internal sealed partial class DeepLGateway(
    HttpClient client,
    IOptions<DeepLOptions> options,
    ILogger<DeepLGateway> logger
) : ITranslationProvider
{
    public const string ProviderName = "deepl";

    private const string TraceHeader = "X-Trace-ID";

    /// <summary>The quota of the account is used up.</summary>
    private const HttpStatusCode QuotaUsedUp = (HttpStatusCode)456;

    /// <summary>A letter goes as it is: written as an escape it takes up to six times its room, and a call has a limit.</summary>
    private static readonly JsonSerializerOptions Sent = new(JsonSerializerOptions.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// The languages of the catalogue, as DeepL calls them. It gives no Spanish of Argentina: its reader understands the
    /// general one.
    /// </summary>
    private static readonly FrozenDictionary<Locale, string> Targets = new Dictionary<string, string>(
        StringComparer.Ordinal
    )
    {
        ["de"] = "DE",
        ["en"] = "EN-US",
        ["es"] = "ES-419",
        ["fr"] = "FR",
        ["it"] = "IT",
        ["pt"] = "PT-PT",
        ["pt-BR"] = "PT-BR",
    }.ToFrozenDictionary(pair => Locale.Create(pair.Key).Value, pair => pair.Value);

    public string Name => ProviderName;

    public IReadOnlyList<Locale> Languages { get; } =
    [.. Targets.Keys.OrderBy(language => language.Value, StringComparer.Ordinal)];

    public async Task<ProviderAnswer> TranslateAsync(ProviderRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrEmpty(options.Value.ApiKey))
        {
            Log.NoKey(logger);
            return ProviderAnswer.Failed(FailureReason.Unavailable);
        }

        using var message = Message(HttpMethod.Post, "v2/translate");
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limited.CancelAfter(options.Value.Timeout);
        try
        {
            message.Content = JsonContent.Create(
                new DeepLRequest(
                    request.Texts,
                    // It takes the language alone here: es-AR is refused.
                    request.From.Language.ToUpperInvariant(),
                    Targets[request.To],
                    $"{string.Join(". ", request.Context.Surrounding.Prepend(request.Context.Kind))}."
                ),
                options: Sent
            );
            using var response = await client.SendAsync(message, limited.Token);
            return await ReadAsync(response, request.Texts.Count, limited.Token);
        }
#pragma warning disable CA1031 // Whatever stops the call (the network, the time, an open circuit, a body that is not JSON) is DeepL being out of reach.
        catch (Exception failure) when (!cancellationToken.IsCancellationRequested)
#pragma warning restore CA1031
        {
            Log.OutOfReach(logger, KindOf(failure));
            return ProviderAnswer.Failed(FailureReason.Unavailable);
        }
    }

    public async Task<double?> UsedAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(options.Value.ApiKey))
            return null;

        using var message = Message(HttpMethod.Get, "v2/usage");
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limited.CancelAfter(options.Value.Timeout);
        try
        {
            using var response = await client.SendAsync(message, limited.Token);
            if (response.IsSuccessStatusCode)
                return (await response.Content.ReadFromJsonAsync<DeepLUsage>(limited.Token))?.Share;

            Log.Busy(logger, (int)response.StatusCode, TraceOf(response));
        }
#pragma warning disable CA1031 // Whatever stops the call is DeepL being out of reach: it is asked again the next hour.
        catch (Exception failure) when (!cancellationToken.IsCancellationRequested)
#pragma warning restore CA1031
        {
            Log.OutOfReach(logger, KindOf(failure));
        }

        return null;
    }

    /// <summary>What went wrong with a call, without a word of it: the name was not found, the connection was refused.</summary>
    private static string KindOf(Exception failure) =>
        failure switch
        {
            OperationCanceledException => "Timeout",
            HttpRequestException request => request.HttpRequestError.ToString(),
            _ => failure.GetType().Name,
        };

    private static string? TraceOf(HttpResponseMessage response) =>
        response.Headers.TryGetValues(TraceHeader, out var values) ? values.FirstOrDefault() : null;

    private HttpRequestMessage Message(HttpMethod method, string path)
    {
        HttpRequestMessage message = new(method, new Uri(path, UriKind.Relative));
        message.Headers.TryAddWithoutValidation("Authorization", $"DeepL-Auth-Key {options.Value.ApiKey}");
        return message;
    }

    private async Task<ProviderAnswer> ReadAsync(
        HttpResponseMessage response,
        int texts,
        CancellationToken cancellationToken
    )
    {
        var trace = TraceOf(response);
        if (response.IsSuccessStatusCode)
        {
            var answer = await response.Content.ReadFromJsonAsync<DeepLAnswer>(cancellationToken);
            string[] translated =
            [
                .. (answer?.Translations ?? []).Select(one => one.Text).OfType<string>().Where(text => text.Length > 0),
            ];
            if (translated.Length == texts)
                return ProviderAnswer.Of(translated);

            // It is paid already, and asking again would pay for the same.
            Log.Rejected(logger, (int)response.StatusCode, trace);
            return ProviderAnswer.Failed(FailureReason.Rejected);
        }

        var status = (int)response.StatusCode;
        switch (response.StatusCode)
        {
            case HttpStatusCode.BadRequest or HttpStatusCode.NotFound or HttpStatusCode.RequestEntityTooLarge:
                Log.Rejected(logger, status, trace);
                return ProviderAnswer.Failed(FailureReason.Rejected);
            case HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or QuotaUsedUp:
                Log.NeedsAPerson(logger, status, trace);
                return ProviderAnswer.Failed(FailureReason.Unavailable);
            case HttpStatusCode.TooManyRequests:
                Log.Busy(logger, status, trace);
                return ProviderAnswer.Failed(
                    FailureReason.Busy,
                    response.Headers.RetryAfter?.Delta ?? options.Value.CallsWindow
                );
            default:
                Log.Busy(logger, status, trace);
                return ProviderAnswer.Failed(FailureReason.Unavailable, response.Headers.RetryAfter?.Delta);
        }
    }

    private static partial class Log
    {
        [LoggerMessage(LogLevel.Warning, "Nothing is translated: DeepL has no key")]
        public static partial void NoKey(ILogger logger);

        [LoggerMessage(LogLevel.Warning, "DeepL did not answer ({Kind})")]
        public static partial void OutOfReach(ILogger logger, string kind);

        [LoggerMessage(LogLevel.Warning, "DeepL answered {Status} (call {Trace})")]
        public static partial void Busy(ILogger logger, int status, string? trace);

        [LoggerMessage(LogLevel.Warning, "DeepL gives no translation of a text: it answered {Status} (call {Trace})")]
        public static partial void Rejected(ILogger logger, int status, string? trace);

        [LoggerMessage(
            LogLevel.Error,
            "DeepL translates nothing until a person looks at its key or its quota: it answered {Status} (call {Trace})"
        )]
        public static partial void NeedsAPerson(ILogger logger, int status, string? trace);
    }
}
