namespace Frappe.Hosting.Defaults;

/// <summary>Where every runtime host answers about its health. Neither path exposes anything sensitive.</summary>
public static class HealthPaths
{
    /// <summary>The process responds. Never checks a dependency.</summary>
    public const string Live = "/health/live";

    /// <summary>The host can do its work: every critical dependency answers.</summary>
    public const string Ready = "/health/ready";
}
