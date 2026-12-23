using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Triggers;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>One entry of the audit, before it is written.</summary>
internal sealed record AuditEntry
{
    /// <summary>What is kept as long as a change is.</summary>
    public const string ActivityStream = "activity";

    /// <summary>What is kept less: who came in, and who was not let.</summary>
    public const string AccessStream = "access";

    public const string ChangeKind = "change";

    public const string ReadKind = "read";

    public const string DeniedKind = "denied";

    public const string SessionKind = "session";

    public const string Success = "success";

    public const string Failure = "failure";

    public const string Denied = "denied";

    public required Guid Id { get; init; }

    public required DateTimeOffset At { get; init; }

    public required string Stream { get; init; }

    public required string Kind { get; init; }

    public required string Result { get; init; }

    public required TenantId? TenantId { get; init; }

    public required string Module { get; init; }

    public required string Action { get; init; }

    public required Guid OperationId { get; init; }

    public required string? CorrelationId { get; init; }

    public required string? SessionId { get; init; }

    public required Actor Actor { get; init; }

    /// <summary>Who started it, when it is not who did it.</summary>
    public required ActorReference? Initiator { get; init; }

    public required string? Reason { get; init; }

    /// <summary>Where the person asked from; none for work no request started.</summary>
    public required TriggerSource? Source { get; init; }

    public required IReadOnlyList<AuditTarget> Targets { get; init; }

    /// <summary>How many times it happened: more than one when it is told once at the end.</summary>
    public int Repeated { get; init; } = 1;

    /// <summary>What its fields take, which is what makes one entry larger than another.</summary>
    public long Bytes => Targets.Sum(target => (long)(target.Fields?.Length ?? 0));

    // A personal value never appears in a log or a debugger string, and the reason is one.
    public override string ToString() => $"{Kind} {Action} {Id}";
}
