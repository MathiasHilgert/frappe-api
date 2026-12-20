using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace Frappe.Geo.IntegrationTests;

/// <summary>
/// The government's site, as tests want it: the files it publishes, by year, each with its entity tag. A year it
/// does not publish answers 404, and a year that is down answers 500.
/// </summary>
internal sealed class MinistryServer
{
    public const string Address = "https://ministry.test/";
    public const string Path = "holidays-{year}.json";

    private readonly ConcurrentDictionary<int, (string Tag, byte[] Content)> _files = new();
    private readonly ConcurrentDictionary<int, HttpStatusCode> _answers = new();
    private readonly ConcurrentDictionary<int, bool> _stalled = new();
    private int _notModified;

    /// <summary>How many times it answered that a file had not changed.</summary>
    public int NotModified => _notModified;

    /// <summary>One of the files the government really published, as the tests keep it.</summary>
    public static string Real(int year) =>
        File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "Ministry", $"holidays-{year}.json"));

    /// <summary>Publishes the file of a year; another file of the same year replaces it.</summary>
    public void Publish(int year, string content) =>
        _files[year] = ($"\"{Guid.NewGuid():N}\"", Encoding.UTF8.GetBytes(content));

    public void Down(int year) => Answer(year, HttpStatusCode.InternalServerError);

    /// <summary>Answers that year with the headers of a file and never sends a byte of it.</summary>
    public void Stall(int year) => _stalled[year] = true;

    /// <summary>Answers every request for that year with this status and no file.</summary>
    public void Answer(int year, HttpStatusCode status) => _answers[year] = status;

    internal sealed class Wire(MinistryServer server) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var name = request.RequestUri!.Segments[^1];
            var year = int.Parse(
                name["holidays-".Length..^".json".Length],
                System.Globalization.CultureInfo.InvariantCulture
            );
            if (server._stalled.ContainsKey(year))
            {
                return Task.FromResult(
                    new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new NeverEndingStream()) }
                );
            }

            if (server._answers.TryGetValue(year, out var status))
                return Task.FromResult(new HttpResponseMessage(status));

            if (!server._files.TryGetValue(year, out var file))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

            if (request.Headers.IfNoneMatch.Any(tag => string.Equals(tag.Tag, file.Tag, StringComparison.Ordinal)))
            {
                Interlocked.Increment(ref server._notModified);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotModified));
            }

            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(file.Content) };
            response.Headers.ETag = new(file.Tag);
            return Task.FromResult(response);
        }
    }

    /// <summary>A body that stays open: reading it waits until the reader gives up.</summary>
    private sealed class NeverEndingStream : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default
        )
        {
            TaskCompletionSource<int> never = new(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var given = cancellationToken.Register(() => never.TrySetCanceled(cancellationToken));
            return await never.Task;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush() { }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
