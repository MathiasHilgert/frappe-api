namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>A property of an aggregate, or of something it owns, as the audit sees it.</summary>
/// <param name="Name">Its name, from the aggregate down: <c>parts.quantity</c>.</param>
/// <param name="Treatment">What is written of it.</param>
/// <param name="Reason">Why it is left out, when it is.</param>
internal sealed record AuditField(string Name, AuditTreatment Treatment, string? Reason = null);
