namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>How what an entry tells ended.</summary>
public enum AuditEntryResult
{
    Success = 0,

    Failure = 1,

    Denied = 2,
}
