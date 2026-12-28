namespace Frappe.Hosting.Defaults;

/// <summary>
/// What a development machine may do without: a real session. It is off by default and refuses to start outside the
/// Development environment.
/// </summary>
public sealed class DevelopmentOptions
{
    public const string Section = "Development";

    /// <summary>The scheme of the development authenticator: <c>Authorization: Development alice</c>.</summary>
    public const string Scheme = "Development";

    /// <summary>
    /// Accept <c>Authorization: Development &lt;subject&gt;[@&lt;tenant&gt;]</c> as a session. A route of the caller's
    /// own needs a UUID as the subject, as every real one is.
    /// </summary>
    public bool Authentication { get; set; }
}
