namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>Something an entry of the audit is about.</summary>
/// <param name="Type">What kind of thing: <c>widgets.widget</c>.</param>
/// <param name="Id">Which one.</param>
/// <param name="Name">What a person called it that day; none when it has no name, or a personal one.</param>
/// <param name="Change">What happened to it; none when the entry is only about it.</param>
/// <param name="Fields">What changed of it.</param>
public sealed record AuditLogTarget(
    string Type,
    string Id,
    string? Name,
    AuditTargetChange? Change,
    IReadOnlyList<AuditLogField> Fields
);
