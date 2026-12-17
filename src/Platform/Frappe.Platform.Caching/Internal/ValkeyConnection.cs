using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Frappe.Platform.Caching.Internal;

/// <summary>
/// The host's one connection to Valkey, opened by whoever needs it first. It never fails to open: while Valkey is
/// down it keeps trying on its own and every command fails at once, so a request never waits for a cache.
/// </summary>
internal sealed class ValkeyConnection(IOptions<CacheOptions> options) : IAsyncDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(1);

    private readonly Lazy<Task<IConnectionMultiplexer>> _multiplexer = new(() => ConnectAsync(options.Value));

    public Task<IConnectionMultiplexer> MultiplexerAsync() => _multiplexer.Value;

    public async ValueTask<IDatabase> DatabaseAsync() => (await _multiplexer.Value).GetDatabase();

    public async ValueTask DisposeAsync()
    {
        if (_multiplexer.IsValueCreated)
            await (await _multiplexer.Value).DisposeAsync();
    }

    private static async Task<IConnectionMultiplexer> ConnectAsync(CacheOptions options)
    {
        var configuration = ConfigurationOptions.Parse(options.ConnectionString);
        configuration.AbortOnConnectFail = false;
        configuration.BacklogPolicy = BacklogPolicy.FailFast;
        configuration.ConnectRetry = 1;
        configuration.ConnectTimeout = (int)Patience.TotalMilliseconds;
        configuration.AsyncTimeout = (int)Patience.TotalMilliseconds;
        configuration.ClientName = "frappe";
        return await ConnectionMultiplexer.ConnectAsync(configuration);
    }
}
