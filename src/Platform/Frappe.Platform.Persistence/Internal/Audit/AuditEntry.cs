using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>One entry of the audit, before it is written.</summary>
internal sealed record AuditEntry
{
    /// <summary>What is kept as long as a change is.</summary>
    public const string ActivityStream = "activity";

    public const string ChangeKind = "change";

    public const string Success = "success";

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

    public required IReadOnlyList<AuditTarget> Targets { get; init; }

    /// <summary>What its fields take, which is what makes one entry larger than another.</summary>
    public long Bytes => Targets.Sum(target => (long)(target.Fields?.Length ?? 0));
}
