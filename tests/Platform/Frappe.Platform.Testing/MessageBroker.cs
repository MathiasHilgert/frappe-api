using System.Text;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Messaging;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;

namespace Frappe.Platform.Testing;

/// <summary>A test's own connection to NATS, beside the runtime's.</summary>
public sealed class MessageBroker : IAsyncDisposable
{
    private readonly NatsConnection _connection;
    private readonly NatsJSContext _jetStream;

    private readonly NatsOpts _options;

    internal MessageBroker(string servers, NatsCredentials credentials, string authorityFile)
    {
        _options = NatsOpts.Default with
        {
            Url = servers,
            Name = "frappe-test",
            TlsOpts = new NatsTlsOpts { Mode = TlsMode.Require, CaFile = authorityFile },
            AuthOpts = new NatsAuthOpts { NKey = credentials.PublicKey, Seed = credentials.Seed },
        };
        _connection = new NatsConnection(_options);
        _jetStream = new NatsJSContext(_connection);
    }

    /// <summary>
    /// Publishes a message as the relay would, but with whatever envelope the test chooses: a duplicate id, an
    /// old aggregate version, a missing attribute.
    /// </summary>
    public async Task PublishAsync(
        object payload,
        MessageEnvelope envelope,
        Action<IDictionary<string, string>>? alter = null
    )
    {
        ArgumentNullException.ThrowIfNull(envelope);
        Dictionary<string, string> values = new(envelope.ToHeaders(), StringComparer.Ordinal);
        alter?.Invoke(values);
        NatsHeaders headers = [];
        foreach (var (name, value) in values)
            headers.Add(name, value);

        var acknowledgement = await _jetStream.PublishAsync(
            envelope.Type,
            Encoding.UTF8.GetBytes(MessageJson.Serialize(payload)),
            headers: headers
        );
        acknowledgement.EnsureSuccess();
    }

    /// <summary>
    /// Delivers a scheduled message now, exactly as the stream will when it is due. The stream still delivers its own
    /// copy later, with the same id.
    /// </summary>
    public async Task DeliverNowAsync(string module, Guid messageId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(module);
        var stream = await _jetStream.GetStreamAsync("FRAPPE_" + module.ToUpperInvariant());
        var held = await stream.GetDirectAsync<byte[]>(
            new StreamMsgGetRequest { LastBySubj = $"frappe.{module}._schedules.{messageId:D}" }
        );
        NatsHeaders headers = [];
        foreach (var (name, value) in held.Headers!)
        {
            if (!name.StartsWith("Nats-", StringComparison.OrdinalIgnoreCase))
                headers.Add(name, value);
        }

        var acknowledgement = await _jetStream.PublishAsync(
            headers[MessageHeaders.Type].ToString(),
            held.Data,
            headers: headers
        );
        acknowledgement.EnsureSuccess();
    }

    /// <summary>Whether a module's stream exists yet. A host declares it as it starts, not before.</summary>
    public async Task<bool> HasStreamAsync(string module)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(module);
        try
        {
            await _jetStream.GetStreamAsync("FRAPPE_" + module.ToUpperInvariant());
            return true;
        }
        catch (NatsJSApiException)
        {
            return false;
        }
    }

    /// <summary>Says what the server says when a consumer gives up on a message, whether the stream has it or not.</summary>
    public async Task GiveUpOnAsync(string module, string consumer, ulong sequence)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(module);
        var stream = "FRAPPE_" + module.ToUpperInvariant();
        var acknowledgement = await _jetStream.PublishAsync(
            $"$JS.EVENT.ADVISORY.CONSUMER.MAX_DELIVERIES.{stream}.{consumer}",
            Encoding.UTF8.GetBytes(
                $$"""{"stream":"{{stream}}","consumer":"{{consumer}}","stream_seq":{{sequence}},"deliveries":6}"""
            )
        );
        acknowledgement.EnsureSuccess();
    }

    /// <summary>Stops a consumer, as if no host ran it, until <see cref="ResumeAsync"/>.</summary>
    public async Task PauseAsync(string module, string consumer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(module);
        await _jetStream.PauseConsumerAsync(
            "FRAPPE_" + module.ToUpperInvariant(),
            consumer,
            TimeProvider.System.GetUtcNow().AddHours(1)
        );
    }

    public async Task ResumeAsync(string module, string consumer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(module);
        await _jetStream.ResumeConsumerAsync("FRAPPE_" + module.ToUpperInvariant(), consumer);
    }

    /// <summary>How many messages a module's stream keeps, scheduled ones included.</summary>
    public async Task<long> KeptAsync(string module)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(module);
        return (await _jetStream.GetStreamAsync("FRAPPE_" + module.ToUpperInvariant())).Info.State.Messages;
    }

    /// <summary>The dead letters of a module that belong to one tenant.</summary>
    public Task<IReadOnlyList<DeadLetter>> DeadLettersAsync(string module, TenantId tenant) =>
        DeadLettersAsync(module, MessageHeaders.TenantId, tenant.ToString());

    /// <summary>The dead letters of one message of a module, whatever its tenant or with none.</summary>
    public Task<IReadOnlyList<DeadLetter>> DeadLettersOfAsync(string module, string messageId) =>
        DeadLettersAsync(module, MessageHeaders.Id, messageId);

    /// <summary>
    /// Whether a consumer has delivered and settled everything published so far. Deliveries are in stream order,
    /// so once this holds, every message published before the call has been acknowledged or terminated.
    /// </summary>
    public async Task<bool> IsSettledAsync(string module, string consumer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(module);
        var info = (await _jetStream.GetConsumerAsync("FRAPPE_" + module.ToUpperInvariant(), consumer)).Info;
        return info is { NumPending: 0, NumAckPending: 0 };
    }

    /// <summary>How many messages a consumer gave to the hosts and are not settled yet.</summary>
    public async Task<long> TakenAsync(string module, string consumer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(module);
        var info = (await _jetStream.GetConsumerAsync("FRAPPE_" + module.ToUpperInvariant(), consumer)).Info;
        return info.NumAckPending;
    }

    /// <summary>Whether the server lets a client in that presents no NKey, or that does not encrypt.</summary>
    public async Task<bool> AcceptsAsync(bool withKey, bool withTls)
    {
        var options = _options with
        {
            AuthOpts = withKey ? _options.AuthOpts : NatsAuthOpts.Default,
            TlsOpts = withTls ? _options.TlsOpts : new NatsTlsOpts { Mode = TlsMode.Disable },
        };
        await using var connection = new NatsConnection(options);
        try
        {
            await connection.ConnectAsync();
            await connection.PingAsync();
            return true;
        }
        catch (NatsException)
        {
            return false;
        }
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();

    private async Task<IReadOnlyList<DeadLetter>> DeadLettersAsync(string module, string header, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(module);
        var consumer = await _jetStream.CreateOrderedConsumerAsync("FRAPPE_DLQ_" + module.ToUpperInvariant());
        List<DeadLetter> letters = [];
        await foreach (var entry in consumer.FetchNoWaitAsync<byte[]>(new NatsJSFetchOpts { MaxMsgs = 10_000 }))
        {
            var headers = (entry.Headers ?? []).ToDictionary(
                header => header.Key,
                header => header.Value.ToString(),
                StringComparer.Ordinal
            );
            if (string.Equals(headers.GetValueOrDefault(header), value, StringComparison.Ordinal))
                letters.Add(new DeadLetter(headers, Encoding.UTF8.GetString(entry.Data ?? [])));
        }

        return letters;
    }
}
