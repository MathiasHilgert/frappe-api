using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Frappe.Platform.Testing;

/// <summary>
/// Who prepares pictures, in memory. It reads and writes in the real store with the addresses it is given, as the Worker of
/// Cloudflare does, and opens nothing: a file that says "not a picture" is not one. How the real one resizes, its own tests.
/// </summary>
public sealed class PictureWorker
{
    public const string Address = "https://pictures.test/";
    public const string Secret = "a-secret-of-the-pictures";

    private readonly ConcurrentQueue<Uri> _asked = new();
    private readonly ConcurrentDictionary<string, Func<Task>> _meanwhile = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, HttpStatusCode> _down = new(StringComparer.Ordinal);

    /// <summary>How many times it was asked for a picture.</summary>
    public int AskedOf(Guid picture) => _asked.Count(source => IsOf(source, $"{picture:D}"));

    /// <summary>Answers that about a picture from now on, and prepares nothing.</summary>
    public void Down(Guid picture, HttpStatusCode status = HttpStatusCode.ServiceUnavailable) =>
        _down[$"{picture:D}"] = status;

    public void Up(Guid picture) => _down.TryRemove($"{picture:D}", out _);

    /// <summary>Does something while a picture is being prepared, once.</summary>
    public void Meanwhile(Guid picture, Func<Task> work) => _meanwhile[$"{picture:D}"] = work;

    /// <summary>The wire between a client and this. The client factory owns it.</summary>
    public HttpMessageHandler Connect() => new Wire(this);

    private static bool IsOf(Uri source, string picture) =>
        source.AbsolutePath.Contains(picture, StringComparison.Ordinal);

    private static HttpResponseMessage Refused(string reason) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(new { status = "refused", reason }) };

    private static async Task<HttpResponseMessage> PrepareAsync(
        JsonElement order,
        Uri source,
        CancellationToken cancellationToken
    )
    {
        using var original = await Outside.GetAsync(source, cancellationToken);
        if (original.StatusCode == HttpStatusCode.NotFound)
            return Refused("missing");

        original.EnsureSuccessStatusCode();
        var text = await original.Content.ReadAsStringAsync(cancellationToken);
        if (text.Contains("not a picture", StringComparison.Ordinal))
            return Refused("not_a_picture");

        foreach (var output in order.GetProperty("outputs").EnumerateArray())
        {
            using HttpRequestMessage write = new(HttpMethod.Put, output.GetProperty("url").GetString());
            write.Content = new StringContent($"{text} at {output.GetProperty("width").GetInt32()}");
            write.Content.Headers.ContentType = new MediaTypeHeaderValue("image/webp");
            using var kept = await Outside.SendAsync(write, cancellationToken);
            kept.EnsureSuccessStatusCode();
        }

        var inline = order.GetProperty("inline") is { ValueKind: JsonValueKind.Object } small
            ? Convert.ToBase64String(Encoding.UTF8.GetBytes($"{text} at {small.GetProperty("width").GetInt32()}"))
            : null;
        return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { status = "ready", inline }) };
    }

    private async Task<HttpResponseMessage> AnswerAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method != HttpMethod.Post)
            return new(HttpStatusCode.MethodNotAllowed);

        if (request.Headers.Authorization is not { Scheme: "Bearer", Parameter: Secret })
            return new(HttpStatusCode.Unauthorized);

        var order = await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var source = new Uri(order.GetProperty("source").GetString()!);
        _asked.Enqueue(source);
        var down = _down.FirstOrDefault(one => IsOf(source, one.Key));
        if (down.Key is not null)
            return new(down.Value);

        var meanwhile = _meanwhile.Keys.FirstOrDefault(picture => IsOf(source, picture));
        if (meanwhile is not null && _meanwhile.TryRemove(meanwhile, out var work))
            await work();

        return await PrepareAsync(order, source, cancellationToken);
    }

    private sealed class Wire(PictureWorker worker) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => worker.AnswerAsync(request, cancellationToken);
    }
}
