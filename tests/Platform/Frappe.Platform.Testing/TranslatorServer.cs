using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;

namespace Frappe.Platform.Testing;

/// <summary>Who translates, in memory: it puts the language before the text. How a real one talks, its module tests.</summary>
public sealed class TranslatorServer
{
    private readonly ConcurrentQueue<(string To, string Text)> _calls = new();
    private readonly ConcurrentDictionary<string, string> _contexts = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> _down = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<Task>> _meanwhile = new(StringComparer.Ordinal);

    /// <summary>The languages it was asked a text in, in the words of the provider.</summary>
    public IReadOnlyList<string> AskedOf(string text) =>
        [
            .. _calls
                .Where(call => string.Equals(call.Text, text, StringComparison.Ordinal))
                .Select(call => call.To)
                .Order(StringComparer.Ordinal),
        ];

    /// <summary>What it was told of a text besides the text; none when it was not asked.</summary>
    public string? ContextOf(string text) => _contexts.GetValueOrDefault(text);

    /// <summary>Does not answer about this text in this language.</summary>
    public void Down(string to, string text) => _down[$"{to}: {text}"] = 0;

    public void Up(string to, string text) => _down.TryRemove($"{to}: {text}", out _);

    /// <summary>
    /// Does something while this text is being translated, once. No language of it is answered until that ends: they are
    /// asked at the same time, and each is kept as soon as it is there.
    /// </summary>
    public void Meanwhile(string text, Func<Task> work) => _meanwhile[text] = new(work);

    /// <summary>The wire between a client and this. The client factory owns it.</summary>
    public HttpMessageHandler Connect() => new Wire(this);

    private async Task<HttpResponseMessage> AnswerAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method != HttpMethod.Post)
            return new(HttpStatusCode.OK);

        var asked = await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var to = asked.GetProperty("target_lang").GetString()!;
        var text = asked.GetProperty("text")[0].GetString()!;
        _calls.Enqueue((to, text));
        _contexts[text] = asked.TryGetProperty("context", out var context) ? context.GetString()! : string.Empty;
        if (_meanwhile.TryGetValue(text, out var work))
            await work.Value;

        var translated = $"{to}: {text}";
        return _down.ContainsKey(translated)
            ? new(HttpStatusCode.ServiceUnavailable)
            : new(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { translations = new[] { new { text = translated } } }),
            };
    }

    private sealed class Wire(TranslatorServer server) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => server.AnswerAsync(request, cancellationToken);
    }
}
