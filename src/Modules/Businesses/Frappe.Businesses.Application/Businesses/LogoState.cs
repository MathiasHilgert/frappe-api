namespace Frappe.Businesses.Application.Businesses;

/// <summary>Where the logo that was chosen last is.</summary>
internal enum LogoState
{
    /// <summary>It is the one that is seen.</summary>
    Ready,

    /// <summary>It will be seen in seconds, and twenty minutes later at the latest.</summary>
    Preparing,

    /// <summary>It will not be seen.</summary>
    Refused,
}
