namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>The two places where a crash leaves the database and the stream disagreeing.</summary>
internal enum FaultPoint
{
    /// <summary>The stream acknowledged a message; its outbox row is not yet marked published.</summary>
    RelayAfterStreamAck = 0,

    /// <summary>A consumer committed its unit of work; the message is not yet acknowledged.</summary>
    ConsumerAfterCommit = 1,
}
