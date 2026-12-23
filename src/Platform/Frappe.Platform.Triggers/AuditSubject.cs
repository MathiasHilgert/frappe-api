namespace Frappe.Platform.Triggers;

/// <summary>Something an operation is about, without changing it.</summary>
/// <param name="Aggregate">The kind of thing.</param>
/// <param name="Id">Which one.</param>
public sealed record AuditSubject(Type Aggregate, string Id);
