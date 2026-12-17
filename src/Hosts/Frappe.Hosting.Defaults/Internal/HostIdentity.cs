namespace Frappe.Hosting.Defaults.Internal;

/// <summary>Which host this process is.</summary>
internal sealed record HostIdentity(HostRole Role)
{
    /// <summary>The service name telemetry carries.</summary>
    public string ServiceName =>
        Role switch
        {
            HostRole.Api => "frappe-api",
            HostRole.Worker => "frappe-worker",
            HostRole.Jobs => "frappe-jobs",
            HostRole.Migrator => "frappe-migrator",
            _ => throw new InvalidOperationException($"Unknown host role {Role}."),
        };
}
