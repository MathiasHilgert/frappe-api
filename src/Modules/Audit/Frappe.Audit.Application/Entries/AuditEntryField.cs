namespace Frappe.Audit.Application.Entries;

/// <summary>A field that changed.</summary>
/// <param name="Code">Which one, from the thing down.</param>
/// <param name="Text">The same, in the language of whoever asks; the code when nobody wrote it.</param>
/// <param name="Part">Which part of the thing, when it is of one.</param>
/// <param name="Hidden">Whether its values are not told: the audit never kept them, or the caller may not see them.</param>
/// <param name="Before">What it was; none when there was nothing.</param>
/// <param name="After">What it became; none when nothing is left.</param>
internal sealed record AuditEntryField(
    string Code,
    string Text,
    string? Part,
    bool Hidden,
    object? Before,
    object? After
);
