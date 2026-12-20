using System.Threading.RateLimiting;
using Frappe.Platform.Caching;

namespace Frappe.Hosting.Defaults.Internal.RateLimiting;

/// <summary>
/// The limiter of one caller: it asks the windows every replica shares, and one with none left refuses. When the
/// store does not answer, this replica counts the caller on its own, so an outage of the store weakens the limit and
/// never fails a request.
/// </summary>
internal sealed class SharedWindowLimiter(
    ISharedWindows shared,
    string name,
    IReadOnlyList<SharedWindow> windows,
    Func<RateLimiter> alone,
    TimeProvider time
) : RateLimiter
{
    private readonly Lock _gate = new();
    private RateLimiter? _alone;
    private long _lastAsked = time.GetTimestamp();

    /// <summary>
    /// How long nobody asked: the framework drops the limiter of a caller that went away. It is not idle while what
    /// this replica counted on its own still counts, or a caller that paused would start again with the whole limit.
    /// </summary>
    public override TimeSpan? IdleDuration
    {
        get
        {
            var asked = time.GetElapsedTime(Volatile.Read(ref _lastAsked));
            if (Volatile.Read(ref _alone) is not { } alone)
                return asked;

            return alone.IdleDuration is { } idle ? TimeSpan.FromTicks(Math.Min(idle.Ticks, asked.Ticks)) : null;
        }
    }

    public override RateLimiterStatistics? GetStatistics() => null;

    /// <summary>The count is in the store, and the store is never asked without waiting.</summary>
    protected override RateLimitLease AttemptAcquireCore(int permitCount) => WindowLease.AskAgain;

    protected override async ValueTask<RateLimitLease> AcquireAsyncCore(
        int permitCount,
        CancellationToken cancellationToken
    )
    {
        Volatile.Write(ref _lastAsked, time.GetTimestamp());
        if (await shared.TakeAsync(name, windows, cancellationToken) is { } answer)
            return answer.IsTaken ? WindowLease.Taken : new WindowLease(isAcquired: false, answer.RetryAfter);

        RateLimitTelemetry.CountedAlone();
        return await Alone().AcquireAsync(permitCount, cancellationToken);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _alone?.Dispose();

        base.Dispose(disposing);
    }

    private RateLimiter Alone()
    {
        lock (_gate)
            return _alone ??= alone();
    }
}
