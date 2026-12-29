using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Triggers;

namespace Frappe.Platform.Persistence.Tests;

/// <summary>A run in Spanish, that Ana started unless a test says otherwise.</summary>
internal sealed class SpanishWork : ITriggerContext
{
    public static readonly Locale Spanish = Locale.Create("es").Value;

    public static readonly ActorReference Ana = new(Actor.PersonType, "7f3a");

    public string? ModuleName => "platform";

    public TriggerKind? Trigger { get; init; } = TriggerKind.Endpoint;

    public Type? Message { get; init; }

    public string? Reason => null;

    public TriggerSource? Source => null;

    public IReadOnlyList<AuditSubject> Subjects => [];

    public string? MessageId => null;

    public string? CorrelationId => "0193b3a000007000800000000000000b";

    public long? ExpectedVersion { get; init; }

    public Locale? Locale => Spanish;

    public Guid? OperationId => null;

    public ActorReference? Initiator { get; init; } = Ana;
}
