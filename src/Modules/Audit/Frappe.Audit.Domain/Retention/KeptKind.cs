namespace Frappe.Audit.Domain.Retention;

/// <summary>What is kept for a time of its own.</summary>
internal enum KeptKind
{
    /// <summary>Changes and delicate reads.</summary>
    Activity = 0,

    /// <summary>Sessions and refusals.</summary>
    Access = 1,

    /// <summary>The addresses they were done from.</summary>
    Address = 2,

    /// <summary>The devices they were done from.</summary>
    Device = 3,
}
