namespace Frappe.Platform.Application.Abstractions.Authorization;

public enum PrincipalKind
{
    /// <summary>No session.</summary>
    Anonymous = 0,

    /// <summary>An authenticated caller of the HTTP API.</summary>
    User = 1,

    /// <summary>The platform itself, running a subscriber, a job or a saga step in one tenant.</summary>
    System = 2,
}
