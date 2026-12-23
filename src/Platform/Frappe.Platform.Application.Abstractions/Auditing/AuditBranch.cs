namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>What the audit keeps for a time of its own, in periods that end whole.</summary>
public enum AuditBranch
{
    /// <summary>Changes and delicate reads, by month.</summary>
    Activity = 0,

    /// <summary>Sessions and refusals, by month.</summary>
    Access = 1,

    /// <summary>The addresses, by week.</summary>
    Address = 2,

    /// <summary>The devices, by month.</summary>
    Device = 3,
}
