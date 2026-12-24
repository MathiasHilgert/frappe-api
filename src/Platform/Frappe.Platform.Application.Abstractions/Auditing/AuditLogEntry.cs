using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>An entry of the audit as it was written, with what is personal in it readable.</summary>
public sealed record AuditLogEntry
{
    public required Guid Id { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }

    public required AuditEntryKind Kind { get; init; }

    public required AuditEntryResult Result { get; init; }

    /// <summary>What was done: <c>widgets.archive_widget</c>.</summary>
    public required string Action { get; init; }

    public required Guid OperationId { get; init; }

    /// <summary>Who did it. The name is the one of that day, or none once it was erased.</summary>
    public required Actor Actor { get; init; }

    /// <summary>
    /// Who started it, when it is not who did it. An entry keeps no name of them: this is the last one they had in what
    /// they did themselves, where whoever asks can read it.
    /// </summary>
    public Actor? Initiator { get; init; }

    /// <summary>The browser and the system it was done from.</summary>
    public string? Device { get; init; }

    /// <summary>The address it was done from. Only whoever runs the platform is given it.</summary>
    public string? Address { get; init; }

    public string? Reason { get; init; }

    /// <summary>
    /// How many times it happened, at least: more than one when it is told once at the end, and fewer than there were when
    /// the count was lost half way.
    /// </summary>
    public required int Repeated { get; init; }

    /// <summary>The things it is about, or the first of them.</summary>
    public required IReadOnlyList<AuditLogTarget> Targets { get; init; }

    /// <summary>How many things it is about.</summary>
    public required int TargetCount { get; init; }

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => $"{Kind} {Action} {Id}";
}
