using Frappe.Platform.Domain;

namespace Frappe.Platform.Triggers;

/// <summary>What a capability may know about the trigger running in the current scope.</summary>
public interface ITriggerContext
{
    /// <summary>The module the trigger belongs to; its outbox takes the messages the trigger sends.</summary>
    string? ModuleName { get; }

    /// <summary>The id of the message being handled, which becomes the causation of every message it sends.</summary>
    string? MessageId { get; }

    /// <summary>The correlation id the incoming message carried.</summary>
    string? CorrelationId { get; }

    /// <summary>The version the caller expects the aggregate it changes to have, when it said so.</summary>
    long? ExpectedVersion { get; }

    /// <summary>The language of the run, which every message it sends carries on.</summary>
    Locale? Locale { get; }
}
