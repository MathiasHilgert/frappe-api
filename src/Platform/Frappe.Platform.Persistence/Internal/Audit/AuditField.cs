using Microsoft.EntityFrameworkCore.Metadata;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>A property of an aggregate, or of a part of it, as the audit sees it.</summary>
/// <param name="Name">Its name, from the aggregate down: <c>parts.quantity</c>.</param>
/// <param name="Treatment">What is written of it.</param>
/// <param name="Column">What tells whether it changed: the property itself, or the ciphertext of a personal one.</param>
/// <param name="Reason">Why it is left out, when it is.</param>
internal sealed record AuditField(
    string Name,
    AuditTreatment Treatment,
    IReadOnlyProperty Column,
    string? Reason = null
);
