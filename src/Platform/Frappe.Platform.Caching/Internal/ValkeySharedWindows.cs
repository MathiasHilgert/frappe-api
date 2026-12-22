using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Frappe.Platform.Caching.Internal;

/// <summary>
/// The windows in Valkey. A window is a hash with a counter per segment of time, and one script reads and raises all
/// the windows of a caller, so two replicas never both take the last one.
/// </summary>
internal sealed partial class ValkeySharedWindows(
    ValkeyConnection valkey,
    TimeProvider time,
    ILogger<ValkeySharedWindows> logger
) : ISharedWindows
{
    private const string Prefix = "frappe:windows:";

    /// <summary>
    /// How finely a window slides. The oldest segment counts whole until it leaves, so the window is never shorter
    /// than it says and at most one segment longer: a minute is a minute and a second. Each replica tells the time by
    /// its own clock, so this holds as far as the clocks agree.
    /// </summary>
    private const int Segments = 60;

    // KEYS: the windows. ARGV: now, then for each window its limit, how long a segment is, and how many before the
    // current one still count, and at last whether to take one. Answers zero when there was one in each, or how long to
    // wait for the last of them.
    private const string Take = """
        local now = tonumber(ARGV[1])
        local wait = 0
        for w, key in ipairs(KEYS) do
            local limit = tonumber(ARGV[w * 3 - 1])
            local length = tonumber(ARGV[w * 3])
            local before = tonumber(ARGV[w * 3 + 1])
            local oldest = math.floor(now / length) - before
            local kept = redis.call('HGETALL', key)
            local segments = {}
            local over = 1 - limit
            for f = 1, #kept, 2 do
                local segment = tonumber(kept[f])
                if segment < oldest then
                    redis.call('HDEL', key, kept[f])
                else
                    segments[#segments + 1] = { segment, tonumber(kept[f + 1]) }
                    over = over + tonumber(kept[f + 1])
                end
            end
            table.sort(segments, function(one, other) return one[1] < other[1] end)
            for _, segment in ipairs(segments) do
                if over <= 0 then
                    break
                end
                over = over - segment[2]
                if over <= 0 then
                    wait = math.max(wait, (segment[1] + before + 1) * length - now)
                end
            end
        end
        if wait > 0 or ARGV[#KEYS * 3 + 2] == '0' then
            return wait
        end
        for w, key in ipairs(KEYS) do
            local length = tonumber(ARGV[w * 3])
            local current = math.floor(now / length)
            redis.call('HINCRBY', key, string.format('%.0f', current), 1)
            redis.call('PEXPIRE', key, (current + tonumber(ARGV[w * 3 + 1]) + 1) * length - now)
        end
        return 0
        """;

    // After a failure the replica stops asking for a moment, as the cache does. While the store hangs, what asks at the
    // end of a pause waits for it, and the rest does not.
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(5);

    private int _isOutOfReach;
    private long _failedAt;

    public async ValueTask<WindowAnswer?> TakeAsync(
        string name,
        IReadOnlyList<SharedWindow> windows,
        CancellationToken cancellationToken
    )
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(windows);
        cancellationToken.ThrowIfCancellationRequested();
        return await EvaluateAsync(name, windows, takes: true, cancellationToken) is { } left
            ? new WindowAnswer(IsTaken: left == 0, TimeSpan.FromMilliseconds(left))
            : null;
    }

    public async ValueTask<TimeSpan?> WaitAsync(
        string name,
        IReadOnlyList<SharedWindow> windows,
        CancellationToken cancellationToken
    )
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(windows);
        cancellationToken.ThrowIfCancellationRequested();
        return await EvaluateAsync(name, windows, takes: false, cancellationToken) is { } left and > 0
            ? TimeSpan.FromMilliseconds(left)
            : null;
    }

    public async ValueTask ForgetAsync(
        string name,
        IReadOnlyList<SharedWindow> windows,
        CancellationToken cancellationToken
    )
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(windows);
        cancellationToken.ThrowIfCancellationRequested();
        var (keys, _) = Arguments(name, windows);
        await AskAsync(database => database.KeyDeleteAsync(keys), cancellationToken);
    }

    /// <summary>
    /// The name may be an address or a person, so the store does not show it. That is no secret from whoever is set on
    /// finding it: the addresses of IPv4 are few enough to try them all. A window is gone soon after it ends.
    /// </summary>
    private static string Hash(string name) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(name)).AsSpan(0, 16));

    private ValueTask<long?> EvaluateAsync(
        string name,
        IReadOnlyList<SharedWindow> windows,
        bool takes,
        CancellationToken cancellationToken
    )
    {
        var (keys, values) = Arguments(name, windows);
        return AskAsync(
            async database => (long)await database.ScriptEvaluateAsync(Take, keys, [.. values, takes ? 1 : 0]),
            cancellationToken
        );
    }

    /// <summary>What the store answers, or <see langword="null"/> while it is out of reach.</summary>
    private async ValueTask<long?> AskAsync(Func<IDatabase, Task<long>> ask, CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _isOutOfReach) == 1 && time.GetElapsedTime(Volatile.Read(ref _failedAt)) < Pause)
            return null;

        try
        {
            var database = await valkey.DatabaseAsync();
            var answer = await ask(database).WaitAsync(cancellationToken);
            if (Interlocked.Exchange(ref _isOutOfReach, 0) == 1)
                Log.Reached(logger);

            return answer;
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException)
        {
            Volatile.Write(ref _failedAt, time.GetTimestamp());

            // Once per outage: every request would say the same.
            if (Interlocked.Exchange(ref _isOutOfReach, 1) == 0)
                Log.OutOfReach(logger, exception);

            return null;
        }
    }

    private (RedisKey[] Keys, RedisValue[] Values) Arguments(string name, IReadOnlyList<SharedWindow> windows)
    {
        // The braces keep every window of a caller on one node of a cluster.
        var caller = $"{Prefix}{{{Hash(name)}}}:";
        var keys = new RedisKey[windows.Count];
        List<RedisValue> values = [time.GetUtcNow().ToUnixTimeMilliseconds()];
        for (var index = 0; index < windows.Count; index++)
        {
            var window = windows[index];
            var length = (long)window.Length.TotalMilliseconds;
            var before = window.Slides ? Segments : 0;
            var segment = window.Slides ? (length + Segments - 1) / Segments : length;
            keys[index] = caller + string.Create(CultureInfo.InvariantCulture, $"{segment}:{before}");
            values.AddRange([window.Limit, segment, before]);
        }

        return (keys, [.. values]);
    }

    private static partial class Log
    {
        [LoggerMessage(
            EventId = 1,
            Level = LogLevel.Warning,
            Message = "The shared windows are out of reach: each replica counts on its own until they answer."
        )]
        public static partial void OutOfReach(ILogger logger, Exception exception);

        [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "The shared windows answer again.")]
        public static partial void Reached(ILogger logger);
    }
}
