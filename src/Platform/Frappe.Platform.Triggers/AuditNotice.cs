using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Triggers;

/// <summary>Something that happened and changed nothing, for the audit to write.</summary>
public sealed record AuditNotice
{
    public required AuditNoticeKind Kind { get; init; }

    /// <summary>What was asked for.</summary>
    public required TriggerDescriptor Descriptor { get; init; }

    /// <summary>The run it belongs to.</summary>
    public required Guid OperationId { get; init; }

    /// <summary>Whose it is: the tenant it was asked in, or none.</summary>
    public required TenantId? TenantId { get; init; }

    public required Actor Actor { get; init; }

    public string? SessionId { get; init; }

    public string? CorrelationId { get; init; }

    public ActorReference? Initiator { get; init; }

    public string? Reason { get; init; }

    public TriggerSource? Source { get; init; }

    /// <summary>What it was about, when the handler said so.</summary>
    public IReadOnlyList<AuditSubject> Subjects { get; init; } = [];

    /// <summary>
    /// The tenant somebody named and is no member of. The entry is of no tenant: anybody could otherwise fill the audit
    /// of somebody else.
    /// </summary>
    public TenantId? NamedTenant { get; init; }

    // A personal value never appears in a log or a debugger string, and the reason is one.
    public override string ToString() => $"{Kind} {Descriptor.Name} {OperationId}";
}
