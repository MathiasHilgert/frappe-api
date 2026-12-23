namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>What happened to a thing an entry is about.</summary>
public enum AuditTargetChange
{
    Created = 0,

    Changed = 1,

    Deleted = 2,
}
