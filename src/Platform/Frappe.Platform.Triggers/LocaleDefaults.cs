namespace Frappe.Platform.Triggers;

/// <summary>Which languages of a run its caller did not ask for.</summary>
[Flags]
public enum LocaleDefaults
{
    /// <summary>They asked for both, or a message brought them.</summary>
    None = 0,

    /// <summary>The one of the texts of the system.</summary>
    System = 1,

    /// <summary>The one of what a business writes.</summary>
    Reader = 2,
}
