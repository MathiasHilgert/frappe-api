using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.NKeys;

namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>The host's one connection to NATS. Only the platform runtime holds it; module code never publishes.</summary>
internal sealed class NatsSession(IOptions<NatsOptions> options, ILoggerFactory loggers) : IAsyncDisposable
{
    public NatsConnection Connection { get; } = new(Build(options.Value, loggers));

    public NatsJSContext JetStream => field ??= new NatsJSContext(Connection);

    public ValueTask DisposeAsync() => Connection.DisposeAsync();

    private static NatsOpts Build(NatsOptions options, ILoggerFactory loggers)
    {
        var built = NatsOpts.Default with
        {
            Url = options.Servers,
            Name = "frappe",
            LoggerFactory = loggers,
            TlsOpts = new NatsTlsOpts
            {
                Mode = options.RequireTls ? TlsMode.Require : TlsMode.Disable,
                CaFile = options.CaFile,
            },
        };
        if (string.IsNullOrWhiteSpace(options.Seed))
            return built;

        using var key = KeyPair.FromSeed(options.Seed);
        return built with
        {
            AuthOpts = new NatsAuthOpts { NKey = key.GetPublicKey(), Seed = options.Seed },
        };
    }
}
