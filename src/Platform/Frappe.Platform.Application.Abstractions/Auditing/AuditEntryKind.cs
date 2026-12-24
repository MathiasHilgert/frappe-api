namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>What an entry of the audit tells.</summary>
public enum AuditEntryKind
{
    /// <summary>Something was changed.</summary>
    Change = 0,

    /// <summary>Somebody looked at something delicate.</summary>
    Read = 1,

    /// <summary>Somebody asked for what they may not do.</summary>
    Denied = 2,

    /// <summary>Somebody came in, went out or tried to.</summary>
    Session = 3,
}
