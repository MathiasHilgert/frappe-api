using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Messaging;

/// <summary>A delivered message: its payload and what its envelope said.</summary>
/// <param name="Payload">The message.</param>
/// <param name="Envelope">The metadata that travelled with it.</param>
/// <param name="IsExpired">Whether the deadline of an asynchronous command has passed on this host's clock.</param>
/// <typeparam name="T">The message type.</typeparam>
public sealed record IncomingMessage<T>(T Payload, MessageEnvelope Envelope, bool IsExpired)
    where T : class
{
    public string Id => Envelope.Id;

    /// <summary>The tenant of the message; none for an event whose contract is global.</summary>
    public TenantId? TenantId => Envelope.TenantId;

    public DateTimeOffset OccurredAt => Envelope.Time;

    /// <summary>
    /// The committed version of the aggregate that raised the message, when there is one. What an aggregate raised
    /// as it was deleted carries the version after its last committed one.
    /// </summary>
    public long? AggregateVersion => Envelope.AggregateVersion;
}
