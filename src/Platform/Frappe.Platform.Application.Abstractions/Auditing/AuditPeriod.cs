namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>A period the audit holds.</summary>
/// <param name="Branch">Of what.</param>
/// <param name="Starts">Its first day, in UTC.</param>
/// <param name="HasRoom">Whether there is room for it. What came with none is kept apart, and ends the same way.</param>
public sealed record AuditPeriod(AuditBranch Branch, DateOnly Starts, bool HasRoom = true);
