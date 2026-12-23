namespace Frappe.Platform.Triggers;

/// <summary>Something an operation is about, without changing it.</summary>
/// <param name="Kind">The kind of thing, as its module calls it in PascalCase: the name of an aggregate, nearly always.</param>
/// <param name="Id">Which one.</param>
public sealed record AuditSubject(string Kind, string Id);
