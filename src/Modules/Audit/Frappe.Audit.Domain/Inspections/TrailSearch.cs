using Frappe.Audit.Domain.Entries;

namespace Frappe.Audit.Domain.Inspections;

/// <summary>What whoever runs the platform looks for in the audit. What it leaves out does not filter.</summary>
internal sealed record TrailSearch
{
    /// <summary>One entry, with up to a thousand things it touched.</summary>
    public EntryId? Entry { get; init; }

    public DateTimeOffset? From { get; init; }

    public DateTimeOffset? To { get; init; }

    public AuditKey? ActorType { get; init; }

    public AuditKey? ActorId { get; init; }

    public AuditKey? TargetType { get; init; }

    public AuditKey? TargetId { get; init; }

    public AuditKey? Action { get; init; }

    public OperationId? OperationId { get; init; }

    /// <summary>The entry to go on from, when there were more than were shown.</summary>
    public EntryId? After { get; init; }

    public TrailSize Size { get; init; } = TrailSize.Usual;
}
