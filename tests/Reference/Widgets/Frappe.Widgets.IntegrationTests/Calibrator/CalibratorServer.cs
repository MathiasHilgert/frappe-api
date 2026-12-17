using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Frappe.Widgets.Infrastructure.Calibrator;

namespace Frappe.Widgets.IntegrationTests.Calibrator;

/// <summary>
/// The provider, in memory, behind the real HTTP client. Like a real one, it remembers idempotency keys and answers
/// by reference, so what it counts is work done and not calls received.
/// </summary>
internal sealed class CalibratorServer
{
    public const string ApiKey = "calibrator-key";

    private readonly ConcurrentDictionary<string, CalibratorJob> _jobs = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, int> _worked = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, int> _posts = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, int> _lookups = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> _keys = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<Guid, byte> _refused = new();
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource> _held = new();

    /// <summary>Refuses to calibrate this widget.</summary>
    public void Refuse(Guid widget) => _refused[widget] = 0;

    /// <summary>Answers about this widget only after <see cref="Release"/>.</summary>
    public void Hold(Guid widget) => _held[widget] = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Release(Guid widget) => _held[widget].TrySetResult();

    /// <summary>How many times the provider really calibrated, for one attempt.</summary>
    public int Calibrated(Guid calibration) => _worked.GetValueOrDefault(calibration.ToString("D"));

    /// <summary>How many times the provider really undid, for one attempt.</summary>
    public int Undone(Guid calibration) => _worked.GetValueOrDefault($"{calibration:D}:undo");

    /// <summary>How many times it was asked to calibrate, whatever it did about it.</summary>
    public int Posts(Guid calibration) => _posts.GetValueOrDefault(calibration.ToString("D"));

    public int Lookups(Guid calibration) => _lookups.GetValueOrDefault(calibration.ToString("D"));

    private static HttpResponseMessage Answer(CalibratorJob job) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(job) };

    private static void Count(ConcurrentDictionary<string, int> counts, string key) =>
        counts.AddOrUpdate(key, 1, (_, count) => count + 1);

    private async Task<HttpResponseMessage> AnswerAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var segments = request.RequestUri!.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments is not ["jobs", ..])
            return new HttpResponseMessage(HttpStatusCode.OK);

        if (!request.Headers.TryGetValues(CalibratorGateway.ApiKeyHeader, out var keys) || keys.Single() is not ApiKey)
            return new HttpResponseMessage(HttpStatusCode.Unauthorized);

        if (request.Method == HttpMethod.Get)
        {
            Count(_lookups, segments[1]);
            return _jobs.TryGetValue(segments[1], out var known)
                ? Answer(known)
                : new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        var key = request.Headers.GetValues(CalibratorGateway.IdempotencyHeader).Single();
        using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
        var reference = body.RootElement.GetProperty("reference").GetString()!;
        Count(_posts, key);
        if (segments.Length == 1)
            await CalibrateAsync(key, reference, body.RootElement.GetProperty("widget").GetGuid(), cancellationToken);
        else if (_keys.TryAdd(key, 0))
        {
            Count(_worked, key);
            _jobs[reference] = new CalibratorJob(reference, CalibratorGateway.Undone);
        }

        return Answer(_jobs[reference]);
    }

    private async Task CalibrateAsync(string key, string reference, Guid widget, CancellationToken cancellationToken)
    {
        if (_held.TryGetValue(widget, out var gate))
            await gate.Task.WaitAsync(cancellationToken);

        if (!_keys.TryAdd(key, 0))
            return;

        var refused = _refused.ContainsKey(widget);
        if (!refused)
            Count(_worked, key);

        _jobs[reference] = new CalibratorJob(reference, refused ? CalibratorGateway.Refused : CalibratorGateway.Done);
    }

    /// <summary>The wire between the gateway's client and the provider. The client factory owns it.</summary>
    internal sealed class Wire(CalibratorServer server) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => server.AnswerAsync(request, cancellationToken);
    }
}
