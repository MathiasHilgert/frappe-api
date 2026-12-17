namespace Frappe.Platform.Messaging;

/// <summary>Wakes the relay early when a unit of work wrote to an outbox. Without it the relay only polls.</summary>
public interface IOutboxSignal
{
    /// <summary>Completes when an outbox was written to, or when <paramref name="timeout"/> passes.</summary>
    ValueTask WaitAsync(TimeSpan timeout, CancellationToken cancellationToken);
}
