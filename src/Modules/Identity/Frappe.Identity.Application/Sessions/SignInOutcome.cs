namespace Frappe.Identity.Application.Sessions;

/// <summary>How a sign-in ended, for the metrics.</summary>
internal enum SignInOutcome
{
    Opened = 0,
    Rejected = 1,
    Limited = 2,

    /// <summary>Somebody who was in proved again who they are.</summary>
    Proven = 3,
}
