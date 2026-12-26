using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NATS.Client.Core;
using NATS.Client.JetStream;

namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>
/// Publishes every module's outbox to its stream. It claims a batch, publishes it with nothing of the database in
/// hand, and settles the claim: a broker that is slow holds no connection, transaction or lock. A row is marked
/// published only after the stream acknowledged it, so a crash in between publishes it again with the same id: the
/// stream's window and then the inbox drop it.
/// </summary>
internal sealed partial class OutboxRelay(
    NatsSession nats,
    Topology topology,
    MessageCatalog catalog,
    IOutboxStore outbox,
    IOutboxSignal signal,
    IRuntimeFaults faults,
    IOptions<MessagingOptions> options,
    TimeProvider time,
    ILogger<OutboxRelay> logger
) : BackgroundService
{
    private const string NotWhatTheContractAllows = "missing, malformed or not what the contract of the message allows";

    /// <summary>How many messages wait for their acknowledgement at once.</summary>
    private const int InFlight = 256;

    /// <summary>The server's code for a message above the limit of its stream.</summary>
    private const int MessageTooLarge = 10054;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.WhenAll(catalog.Modules.Select(module => RelayAsync(module, stoppingToken)));
    }

    /// <summary>The stream holds the message on a subject of its own and delivers it to its real one when due.</summary>
    private static string Hold(OutgoingMessage message, NatsHeaders headers, DateTimeOffset deliverAt)
    {
        headers.Add(Names.ScheduleHeader, Names.ScheduleAt(deliverAt));
        headers.Add(Names.ScheduleTargetHeader, message.Subject);

        // It may be due after the stream forgets. What the stream then delivers expires like any other.
        headers.Add(Names.TimeToLiveHeader, Names.NeverExpires);
        return Names.ScheduleSubject(message.Subject, message.Id);
    }

    /// <summary>The first failure that says why; <see langword="null"/> when every message has its receipt.</summary>
    private static Exception? WhatFailed(
        OutboxClaim claim,
        ConcurrentQueue<OutboxReceipt> receipts,
        ConcurrentQueue<Exception> failures
    )
    {
        if (receipts.Count == claim.Messages.Count)
            return null;

        return failures.FirstOrDefault(failure => failure is not OperationCanceledException)
            ?? new TimeoutException(
                $"The stream acknowledged {receipts.Count} of {claim.Messages.Count} messages in time."
            );
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A relay never stops: whatever failed, the rows are still in the outbox and the next poll publishes them."
    )]
    private async Task RelayAsync(string module, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await topology.EnsureAsync(cancellationToken);
                var claim = await outbox.ClaimAsync(module, settings.BatchSize, settings.Lease, cancellationToken);
                if (claim.Messages.Count > 0)
                    await PublishAsync(module, claim, cancellationToken);

                if (claim.Messages.Count < settings.BatchSize)
                    await signal.WaitAsync(settings.PollInterval, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                Log.RelayFailed(logger, exception, module);
                await Task.Delay(settings.PollInterval, time, cancellationToken)
                    .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    /// <summary>
    /// Publishes a claim and settles it, whatever happened: what arrived is marked, and the rest goes back to the
    /// outbox at once. Then it throws, if something failed, so that the relay waits before it tries again.
    /// </summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The first failure is thrown again once the claim is settled."
    )]
    private async Task PublishAsync(string module, OutboxClaim claim, CancellationToken cancellationToken)
    {
        var patience = options.Value.Lease / 2;
        using CancellationTokenSource late = new(patience, time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, late.Token);
        var stop = either.Token;
        ConcurrentQueue<OutboxReceipt> receipts = new();
        ConcurrentQueue<Exception> failures = new();

        // It is given no token: it would throw, and the claim would not be settled.
        await Parallel.ForEachAsync(
            claim.Messages,
            new ParallelOptions { MaxDegreeOfParallelism = InFlight },
            async (message, _) =>
            {
                if (stop.IsCancellationRequested)
                    return;

                try
                {
                    receipts.Enqueue(await PublishAsync(message, stop));
                }
                catch (Exception exception)
                {
                    failures.Enqueue(exception);
                }
            }
        );

        var failure = cancellationToken.IsCancellationRequested ? null : WhatFailed(claim, receipts, failures);
        try
        {
            // A host that stops still says what it sent. When it cannot, the claim expires and the inbox drops the copies.
            using CancellationTokenSource settling = new(patience, time);
            await outbox.SettleAsync(module, claim, receipts, settling.Token);
        }
        catch (Exception) when (failure is not null)
        {
            // Two things failed, and only the second one is thrown.
            Log.RelayFailed(logger, failure, module);
            throw;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (failure is not null)
            ExceptionDispatchInfo.Throw(failure);
    }

    private async ValueTask<OutboxReceipt> PublishAsync(OutgoingMessage message, CancellationToken cancellationToken)
    {
        if (
            !MessageEnvelope.TryRead(
                message.Headers,
                catalog.IsGlobal(message.Subject),
                out var envelope,
                out var missing
            )
        )
        {
            Log.Refused(logger, message.Id, missing);
            return new(message.Id, $"The attribute '{missing}' is {NotWhatTheContractAllows}.");
        }

        if (
            message.Headers.FirstOrDefault(header => header.Value.AsSpan().ContainsAny('\r', '\n')) is
            { Key: { } broken }
        )
        {
            var reason = $"The attribute '{broken}' contains a line break, which no header can carry.";
            Log.SetAside(logger, message.Id, reason);
            return new(message.Id, reason);
        }

        NatsHeaders headers = [];
        foreach (var (name, value) in message.Headers)
            headers.Add(name, value);

        var subject = message.Subject;
        if (envelope.DeliverAt is { } deliverAt)
            subject = Hold(message, headers, deliverAt);

        if (await PublishAsync(subject, message, headers, cancellationToken) is { } refusal)
        {
            // It would fail the same way forever, and hold back every message of the module behind it.
            Log.SetAside(logger, message.Id, refusal);
            return new(message.Id, refusal);
        }

        await faults.AtAsync(
            FaultPoint.RelayAfterStreamAck,
            message.Headers.GetValueOrDefault(MessageHeaders.TenantId, string.Empty),
            message.Id,
            cancellationToken
        );
        return new(message.Id, Refusal: null);
    }

    /// <summary>
    /// Why the stream can never take this message; <see langword="null"/> when it took it. Any other failure says
    /// something about the stream, not about the message, so it throws and the message is published again.
    /// </summary>
    private async ValueTask<string?> PublishAsync(
        string subject,
        OutgoingMessage message,
        NatsHeaders headers,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var acknowledgement = await nats.JetStream.PublishAsync(
                subject,
                Encoding.UTF8.GetBytes(message.Payload),
                opts: new NatsJSPubOpts { MsgId = message.Id },
                headers: headers,
                cancellationToken: cancellationToken
            );
            return acknowledgement.Error switch
            {
                null => null,
                { ErrCode: MessageTooLarge } error => error.Description,
                { } error => throw new NatsJSApiException(error),
            };
        }
        catch (NatsPayloadTooLargeException exception)
        {
            return exception.Message;
        }
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "The outbox relay of {Module} failed; it retries on the next poll."
        )]
        public static partial void RelayFailed(ILogger logger, Exception exception, string module);

        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "Refused to publish message {MessageId}: the attribute {Attribute} is missing, malformed or not what its contract allows."
        )]
        public static partial void Refused(ILogger logger, string messageId, string attribute);

        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "Message {MessageId} can never be published and was set aside: {Reason}"
        )]
        public static partial void SetAside(ILogger logger, string messageId, string reason);
    }
}
