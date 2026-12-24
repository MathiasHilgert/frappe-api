namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>
/// A field that changed. A value is as it was written: a text, a number, a yes or no, or several of them, in a list or by
/// name.
/// </summary>
/// <param name="Code">Which one, from the thing down: <c>parts.quantity</c>.</param>
/// <param name="Part">Which part of the thing, when it is of one.</param>
/// <param name="IsHidden">Whether the audit kept no value of it, only that it changed.</param>
/// <param name="Before">What it was; none when there was nothing.</param>
/// <param name="After">What it became; none when nothing is left.</param>
public sealed record AuditLogField(string Code, string? Part, bool IsHidden, object? Before, object? After);
