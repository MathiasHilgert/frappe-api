using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Frappe.Platform.Caching.Internal;

internal sealed partial class ValkeySharedCounters(ValkeyConnection valkey, ILogger<ValkeySharedCounters> logger)
    : ISharedCounters
{
    private const string Prefix = "frappe:counters:";

    // Together, or one that lost its end in between would stay for ever.
    private const string AddOne = """
        local count = redis.call('INCR', KEYS[1])
        if count == 1 then
            redis.call('PEXPIRE', KEYS[1], ARGV[1])
        end
        return count
        """;

    public ValueTask<long?> AddAsync(string id, TimeSpan lifetime, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        return AskAsync(
            async database =>
                (long)await database.ScriptEvaluateAsync(AddOne, [Prefix + id], [(long)lifetime.TotalMilliseconds]),
            cancellationToken
        );
    }

    public ValueTask<long?> ReadAsync(string id, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        return AskAsync(
            async database => await database.StringGetAsync(Prefix + id) is { IsNull: false } held ? (long)held : 0,
            cancellationToken
        );
    }

    public async ValueTask ForgetAsync(string id, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        await AskAsync(async database => await database.KeyDeleteAsync(Prefix + id) ? 1 : 0, cancellationToken);
    }

    private async ValueTask<long?> AskAsync(Func<IDatabase, Task<long>> ask, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return await ask(await valkey.DatabaseAsync()).WaitAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException)
        {
            Log.OutOfReach(logger, exception);
            return null;
        }
    }

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Warning, Message = "The shared counters are out of reach.")]
        public static partial void OutOfReach(ILogger logger, Exception exception);
    }
}
