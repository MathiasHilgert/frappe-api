using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;

namespace Frappe.Platform.Triggers;

/// <summary>What a capability may know about the trigger running in the current scope.</summary>
public interface ITriggerContext
{
    /// <summary>The module the trigger belongs to; its outbox takes the messages the trigger sends.</summary>
    string? ModuleName { get; }

    /// <summary>Which of the places where work enters a module started this run; none when nothing is running.</summary>
    TriggerKind? Trigger { get; }

    /// <summary>What this run does: the command, or the trigger itself when it dispatches none.</summary>
    Type? Message { get; }

    /// <summary>Why it is done, when somebody said so.</summary>
    string? Reason { get; }

    /// <summary>Where the person asked from; none for work no request started.</summary>
    TriggerSource? Source { get; }

    /// <summary>What the handler said it is about.</summary>
    IReadOnlyList<AuditSubject> Subjects { get; }

    /// <summary>The id of the message being handled, which becomes the causation of every message it sends.</summary>
    string? MessageId { get; }

    /// <summary>The correlation id the incoming message carried.</summary>
    string? CorrelationId { get; }

    /// <summary>
    /// This run, whatever the number of its attempts and of the units of work it commits; <see langword="null"/> when
    /// none is running. The handling of a message it sends is another one.
    /// </summary>
    Guid? OperationId { get; }

    /// <summary>
    /// Who started the chain this run belongs to: its caller, or whoever its message says, however many messages ago.
    /// <see langword="null"/> when a schedule did, or nobody that is known.
    /// </summary>
    ActorReference? Initiator { get; }

    /// <summary>
    /// The version the caller expects the aggregate it changes to have, when it said so. None while a part of the work that is not of that
    /// aggregate is written.
    /// </summary>
    long? ExpectedVersion { get; }

    /// <summary>The language of the run, which every message it sends carries on.</summary>
    Locale? Locale { get; }
}
