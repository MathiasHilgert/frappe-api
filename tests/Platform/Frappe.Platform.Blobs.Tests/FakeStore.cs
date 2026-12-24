using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Frappe.Platform.Blobs.Tests;

/// <summary>A store that answers what it is told to, and remembers what it was asked.</summary>
internal sealed class FakeStore : IAsyncDisposable
{
    private readonly HttpListener _listener;
    private readonly Func<Asked, int, Answer> _answer;
    private readonly ConcurrentQueue<Asked> _asked = new();
    private readonly Task _serving;

    /// <summary>One that listens from now on.</summary>
    /// <param name="answer">What it answers: what was asked, and how many times that method was before.</param>
    public FakeStore(Func<Asked, int, Answer> answer)
    {
        _answer = answer;
        (_listener, Address) = Listen();
        _serving = ServeAsync();
    }

    public string Address { get; }

    public IReadOnlyList<Asked> AskedFor(string method) =>
        [.. _asked.Where(one => string.Equals(one.Method, method, StringComparison.Ordinal))];

    public async ValueTask DisposeAsync()
    {
        _listener.Stop();
        await _serving;
        _listener.Close();
    }

    /// <summary>
    /// A listener takes no port of its own choice, and another test may take the one that was free a moment ago: then it asks
    /// for another.
    /// </summary>
    private static (HttpListener Listener, string Address) Listen()
    {
        for (var attempt = 1; ; attempt++)
        {
            string address;
            using (var free = new TcpListener(IPAddress.Loopback, 0))
            {
                free.Start();
                address = $"http://127.0.0.1:{((IPEndPoint)free.LocalEndpoint).Port}/";
            }

            HttpListener listener = new();
            listener.Prefixes.Add(address);
            try
            {
                listener.Start();
                return (listener, address);
            }
            catch (HttpListenerException) when (attempt < 20)
            {
                listener.Close();
            }
        }
    }

    private async Task ServeAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException)
            {
                return;
            }

            using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
            Asked asked = new(
                context.Request.HttpMethod,
                context.Request.Url!.AbsolutePath,
                context.Request.Headers["If-None-Match"],
                context.Request.ContentType,
                await reader.ReadToEndAsync()
            );
            var before = AskedFor(asked.Method).Count;
            _asked.Enqueue(asked);
            var (status, body) = _answer(asked, before);
            context.Response.StatusCode = (int)status;
            await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(body ?? string.Empty));
            context.Response.Close();
        }
    }

    internal sealed record Answer(HttpStatusCode Status, string? Body = null);

    internal sealed record Asked(string Method, string Path, string? IfNoneMatch, string? ContentType, string Body);
}
