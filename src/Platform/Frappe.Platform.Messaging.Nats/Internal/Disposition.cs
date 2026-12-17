namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>What the consumer tells the server about a delivery.</summary>
/// <param name="Kind">Acknowledge, retry later or terminate.</param>
/// <param name="ErrorCode">The error code behind a retry or a termination.</param>
internal readonly record struct Disposition(DispositionKind Kind, string? ErrorCode)
{
    public static Disposition Ack { get; } = new(DispositionKind.Ack, ErrorCode: null);

    public static Disposition Retry(string code) => new(DispositionKind.Retry, code);

    public static Disposition Terminate(string code) => new(DispositionKind.Terminate, code);
}
