namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>What the audit writes of a field that changed.</summary>
internal enum AuditTreatment
{
    /// <summary>Its value, before and after.</summary>
    Kept = 0,

    /// <summary>That it changed: the value is of a person.</summary>
    Personal = 1,

    /// <summary>That it changed: the value lets somebody in.</summary>
    Secret = 2,

    /// <summary>That it changed: nobody said what kind of value it is, so it is taken for one that must not be shown.</summary>
    Hidden = 3,

    /// <summary>Nothing. Somebody wrote why.</summary>
    Excluded = 4,
}
