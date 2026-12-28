using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;

namespace Frappe.Platform.Triggers;

/// <summary>One run of a trigger: who it runs as and, for a message, which message it is.</summary>
public sealed record TriggerInvocation
{
    public required TriggerDescriptor Descriptor { get; init; }

    /// <summary>The principal of this run. Its tenant is the tenant of the unit of work.</summary>
    public required ICurrentPrincipal Principal { get; init; }

    /// <summary>The id of the incoming message, for inbox deduplication.</summary>
    public string? MessageId { get; init; }

    /// <summary>The correlation id of the incoming message, passed on to the messages this run sends.</summary>
    public string? CorrelationId { get; init; }

    /// <summary>Who started the chain the incoming message belongs to, when it says so. A caller starts their own.</summary>
    public ActorReference? Initiator { get; init; }

    /// <summary>Why it is done, when whoever starts it has to say so. The handler may say it too.</summary>
    public string? Reason { get; init; }

    /// <summary>Where the person asked from; none for work no request started.</summary>
    public TriggerSource? Source { get; init; }

    /// <summary>The W3C trace context of whatever caused this run, when it arrived in a message rather than in-process.</summary>
    public string? TraceParent { get; init; }

    /// <summary>The idempotency key of an endpoint that opted in, when the caller sent one.</summary>
    public IdempotencyRequest? Idempotency { get; init; }

    /// <summary>The key of a request whose module keeps it itself; the platform reserves nothing for it.</summary>
    public RequestKey? RequestKey { get; init; }

    /// <summary>
    /// The version the caller expects the aggregate it changes to have: the <c>If-Match</c> of an endpoint that
    /// opted in. A change to an aggregate at another version fails.
    /// </summary>
    public long? ExpectedVersion { get; init; }

    /// <summary>
    /// The language of whoever caused this run: negotiated with an HTTP caller, or carried by the message. With
    /// none, the pipeline takes the default of the tenant.
    /// </summary>
    public Locale? Locale { get; init; }

    /// <summary>The language an HTTP caller reads what a business writes in; with none, it is <see cref="Locale"/>.</summary>
    public Locale? Reader { get; init; }

    /// <summary>
    /// The languages among <see cref="Locale"/> and <see cref="Reader"/> that the caller did not ask for: they were taken from
    /// the tenant, or from the platform while there is no tenant.
    /// </summary>
    public LocaleDefaults TakenByDefault { get; init; }

    /// <summary>When the incoming message was first sent, or was due when it was scheduled. A replay keeps the moment of the original.</summary>
    public DateTimeOffset? SentAt { get; init; }

    /// <summary>The deadline carried by an asynchronous command.</summary>
    public DateTimeOffset? ExpiresAt { get; init; }
}
