namespace Frappe.Audit.Application.Entries;

/// <summary>A code, which never changes, and its text in the language of whoever asks.</summary>
internal sealed record AuditEntryText(string Code, string Text);
