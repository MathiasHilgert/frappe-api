using Frappe.Platform.Application.Abstractions.Auditing;

namespace Frappe.Audit.Application.Entries;

/// <summary>Something an entry is about.</summary>
/// <param name="Type">What kind of thing.</param>
/// <param name="Id">Which one.</param>
/// <param name="Name">
/// What it was called that day; none when it has no name, a personal one, or when the caller may not see that kind of thing.
/// </param>
/// <param name="Change">What happened to it; none when the entry is only about it.</param>
/// <param name="Fields">What changed of it.</param>
internal sealed record AuditEntryTarget(
    AuditEntryText Type,
    string Id,
    string? Name,
    AuditTargetChange? Change,
    IReadOnlyList<AuditEntryField> Fields
);
