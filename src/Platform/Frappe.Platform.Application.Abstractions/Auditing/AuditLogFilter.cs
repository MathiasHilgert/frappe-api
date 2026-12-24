namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>Which entries of the audit are asked for. What it leaves out does not filter.</summary>
public sealed record AuditLogFilter
{
    /// <summary>The kinds somebody may see; one they ask for is among them.</summary>
    public required IReadOnlyList<AuditEntryKind> Kinds { get; init; }

    /// <summary>One entry and no other. It comes with up to a thousand things it touched, and not with the first few as in a list.</summary>
    public Guid? EntryId { get; init; }

    /// <summary>From this moment on.</summary>
    public DateTimeOffset? From { get; init; }

    /// <summary>Until this moment, which is left out.</summary>
    public DateTimeOffset? To { get; init; }

    /// <summary>A kind of actor. What they started and somebody else finished is found too.</summary>
    public string? ActorType { get; init; }

    /// <summary>Which one of that kind.</summary>
    public string? ActorId { get; init; }

    /// <summary>A kind of thing: <c>widgets.widget</c>.</summary>
    public string? TargetType { get; init; }

    /// <summary>Which one of that kind.</summary>
    public string? TargetId { get; init; }

    /// <summary>An action: <c>widgets.archive_widget</c>.</summary>
    public string? Action { get; init; }

    public AuditEntryResult? Result { get; init; }

    /// <summary>One run of something, which may have left several entries.</summary>
    public Guid? OperationId { get; init; }
}
