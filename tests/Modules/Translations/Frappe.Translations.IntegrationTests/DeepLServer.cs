using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;

namespace Frappe.Translations.IntegrationTests;

/// <summary>
/// DeepL, in memory, behind the real HTTP client. It answers in the shape the real one did on 2026-12-25, refuses the
/// languages that one refused, and keeps every call.
/// </summary>
internal sealed class DeepLServer
{
    public const string Address = "https://deepl.test/";
    public const string Key = "key-of-the-tests:fx";
    public const string Trace = "a2f7a6e9ff434158865b51736ae02275";

    private static readonly string[] Sources = ["DE", "EN", "ES", "FR", "IT", "PT"];

    private static readonly string[] Targets = ["DE", "EN-US", "ES-419", "FR", "IT", "PT-BR", "PT-PT"];

    private readonly ConcurrentQueue<Call> _calls = new();

    public IReadOnlyList<Call> Calls => [.. _calls];

    /// <summary>What it answers in place of a translation, whatever it is asked.</summary>
    public HttpStatusCode? Answers { get; set; }

    /// <summary>What it says under a 200, in place of the translations.</summary>
    public string? Says { get; set; }

    /// <summary>The calls whose text holds this.</summary>
    public IReadOnlyList<Call> CallsOf(string text) =>
        [.. _calls.Where(call => call.Texts.Any(one => one.Contains(text, StringComparison.Ordinal)))];

    private static string Translations(Call call) =>
        JsonSerializer.Serialize(
            new
            {
                translations = call.Texts.Select(text => new
                {
                    detected_source_language = call.From,
                    text = $"{call.To}: {text}",
                }),
            }
        );

    private async Task<HttpResponseMessage> AnswerAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method != HttpMethod.Post)
            return new(Answers ?? HttpStatusCode.OK)
            {
                Content = new StringContent(Says ?? string.Empty, mediaType: new("application/json")),
            };

        var sent = await request.Content!.ReadAsStringAsync(cancellationToken);
        using var body = JsonDocument.Parse(sent);
        var asked = body.RootElement;
        Call call = new(
            request.RequestUri!.AbsoluteUri,
            request.Headers.GetValues("Authorization").Single(),
            asked.GetProperty("source_lang").GetString()!,
            asked.GetProperty("target_lang").GetString()!,
            asked.GetProperty("context").GetString()!,
            [.. asked.GetProperty("text").EnumerateArray().Select(one => one.GetString()!)],
            sent
        );
        _calls.Enqueue(call);
        var isTaken =
            Sources.Contains(call.From, StringComparer.Ordinal) && Targets.Contains(call.To, StringComparer.Ordinal);
        HttpResponseMessage response = new(Answers ?? (isTaken ? HttpStatusCode.OK : HttpStatusCode.BadRequest));
        response.Headers.Add("X-Trace-ID", Trace);
        response.Content = response.IsSuccessStatusCode
            ? new StringContent(Says ?? Translations(call), mediaType: new("application/json"))
            : JsonContent.Create(new { message = $"It says something of {call.Texts[0]}" });
        return response;
    }

    internal sealed record Call(
        string Address,
        string Authorization,
        string From,
        string To,
        string Context,
        IReadOnlyList<string> Texts,
        string Body
    );

    /// <summary>The wire between the client and the server. The client factory owns it.</summary>
    internal sealed class Wire(DeepLServer server) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => server.AnswerAsync(request, cancellationToken);
    }
}
