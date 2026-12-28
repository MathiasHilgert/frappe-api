using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Frappe.Audit.UnitTests.Seals;

/// <summary>A store that answers what it is told to, and remembers what it was asked.</summary>
internal sealed class FakeStore : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly ConcurrentQueue<Asked> _asked = new();

    private FakeStore(WebApplication app) => _app = app;

    public string Address => _app.Urls.Single();

    /// <summary>One that listens from now on, on a port nobody else has.</summary>
    /// <param name="answer">What it answers: what was asked, and how many times that method was before.</param>
    public static async Task<FakeStore> StartAsync(Func<Asked, int, Answer> answer)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        FakeStore store = new(app);
        app.Run(http => store.ServeAsync(http, answer));
        await app.StartAsync();
        return store;
    }

    public IReadOnlyList<Asked> AskedFor(string method) =>
        [.. _asked.Where(one => string.Equals(one.Method, method, StringComparison.Ordinal))];

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private async Task ServeAsync(HttpContext http, Func<Asked, int, Answer> answer)
    {
        using var reader = new StreamReader(http.Request.Body, Encoding.UTF8);
        Asked asked = new(
            http.Request.Method,
            http.Request.Path,
            http.Request.Headers.IfNoneMatch,
            http.Request.ContentType,
            await reader.ReadToEndAsync(http.RequestAborted)
        );
        var before = AskedFor(asked.Method).Count;
        _asked.Enqueue(asked);
        var (status, body) = answer(asked, before);
        http.Response.StatusCode = (int)status;
        await http.Response.WriteAsync(body ?? string.Empty, http.RequestAborted);
    }

    internal sealed record Answer(HttpStatusCode Status, string? Body = null);

    internal sealed record Asked(string Method, string Path, string? IfNoneMatch, string? ContentType, string Body);
}
