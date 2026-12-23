namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>A period the audit has room for.</summary>
/// <param name="Branch">Of what.</param>
/// <param name="Starts">Its first day, in UTC.</param>
public sealed record AuditPeriod(AuditBranch Branch, DateOnly Starts);
