namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>Where an entry is in the audit. What goes on from it needs nothing of the entry, which may be over by then.</summary>
/// <param name="At">When it was, to the microsecond, as its column has it.</param>
/// <param name="Id">Which one of that moment.</param>
internal sealed record AuditPlace(DateTimeOffset At, Guid Id);
