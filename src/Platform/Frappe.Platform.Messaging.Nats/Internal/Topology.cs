using Microsoft.Extensions.Options;
using NATS.Client.JetStream.Models;

namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>
/// Declares what the runtime needs on the server: one stream and one dead-letter stream per module, the stream
/// that keeps delivery advisories, and one durable pull consumer per subscriber. Declaring is idempotent.
/// </summary>
internal sealed class Topology(NatsSession nats, MessageCatalog catalog, IOptions<MessagingOptions> options)
{
    /// <summary>
    /// How many messages of a consumer may be on their way, in every host together. The ones that wait to be tried again count
    /// too, for up to ten minutes: with few, some that fail would hold up everybody else's. Each host handles as many as it has
    /// room for, whatever this says.
    /// </summary>
    private const int MostUnsettled = 10_000;

    private readonly Lock _gate = new();
    private Task? _declared;

    public Task EnsureAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_declared is null or { IsFaulted: true } or { IsCanceled: true })
                _declared = DeclareAsync(cancellationToken);

            return _declared;
        }
    }

    private async Task DeclareAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var jetStream = nats.JetStream;
        var modules = catalog
            .Modules.Concat(catalog.Subscribers.Select(subscriber => subscriber.Message.Module))
            .Distinct(StringComparer.Ordinal);
        foreach (var module in modules)
        {
            await jetStream.CreateOrUpdateStreamAsync(
                new StreamConfig
                {
                    Name = Names.Stream(module),
                    Subjects = [Names.Subjects(module)],
                    DuplicateWindow = settings.DuplicateWindow,
                    MaxAge = settings.StreamRetention,
                    // A scheduled message says that it never expires. The server never lets a stream give this up again.
                    AllowMsgTTL = true,
                    // The dead-letter forwarder reads the original message by sequence.
                    AllowDirect = true,
                    // Saga timeouts wait in the stream. The server never lets a stream give this up again.
                    AllowMsgSchedules = true,
                },
                cancellationToken
            );
            await jetStream.CreateOrUpdateStreamAsync(
                new StreamConfig
                {
                    Name = Names.DeadLetterStream(module),
                    Subjects = [Names.DeadLetterSubject(module)],
                    DuplicateWindow = settings.DuplicateWindow,
                    MaxAge = settings.DeadLetterRetention,
                },
                cancellationToken
            );
        }

        await DeclareConsumersAsync(settings, cancellationToken);
    }

    private async Task DeclareConsumersAsync(MessagingOptions settings, CancellationToken cancellationToken)
    {
        var jetStream = nats.JetStream;

        // Advisories are core NATS messages: a stream keeps the ones raised while the forwarder is down.
        await jetStream.CreateOrUpdateStreamAsync(
            new StreamConfig
            {
                Name = Names.AdvisoryStream,
                Subjects = [Names.MaxDeliveriesAdvisories, Names.TerminatedAdvisories],
                DuplicateWindow = settings.DuplicateWindow,
                // An advisory points to a message of a module's stream: it is of no use once that one is gone.
                MaxAge = settings.StreamRetention,
            },
            cancellationToken
        );
        await jetStream.CreateOrUpdateConsumerAsync(
            Names.AdvisoryStream,
            new ConsumerConfig
            {
                Name = Names.ForwarderConsumer,
                DurableName = Names.ForwarderConsumer,
                AckPolicy = ConsumerConfigAckPolicy.Explicit,
                AckWait = settings.AckWait,
            },
            cancellationToken
        );

        foreach (var subscriber in catalog.Subscribers)
        {
            await jetStream.CreateOrUpdateConsumerAsync(
                Names.Stream(subscriber.Message.Module),
                new ConsumerConfig
                {
                    Name = subscriber.Consumer,
                    DurableName = subscriber.Consumer,
                    FilterSubject = subscriber.Message.Subject,
                    AckPolicy = ConsumerConfigAckPolicy.Explicit,
                    AckWait = settings.AckWait,
                    MaxDeliver = settings.MaxDeliver,
                    MaxAckPending = MostUnsettled,
                },
                cancellationToken
            );
        }
    }
}
