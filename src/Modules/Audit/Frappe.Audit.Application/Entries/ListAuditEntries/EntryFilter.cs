using Frappe.Platform.Application.Abstractions.Auditing;

namespace Frappe.Audit.Application.Entries.ListAuditEntries;

/// <summary>What somebody looks for in the audit. What it leaves out does not filter.</summary>
internal sealed record EntryFilter
{
    public DateTimeOffset? From { get; init; }

    public DateTimeOffset? To { get; init; }

    public string? ActorType { get; init; }

    public string? ActorId { get; init; }

    public string? TargetType { get; init; }

    public string? TargetId { get; init; }

    public string? Action { get; init; }

    public AuditEntryKind? Kind { get; init; }

    public AuditEntryResult? Result { get; init; }

    public Guid? OperationId { get; init; }

    /// <summary>Whether it can only find what the permission of accesses shows: a change that fails leaves no entry.</summary>
    public bool IsOfAccess =>
        Kind is { } kind and not AuditEntryKind.Change || Result is { } result and not AuditEntryResult.Success;
}
