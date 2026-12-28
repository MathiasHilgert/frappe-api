namespace Frappe.Platform.Scheduling;

/// <summary>
/// Runs once for every active tenant, each in its own unit of work in the Worker: one tenant's failure does not
/// stop the others.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class PerTenantAttribute : Attribute
{
    /// <summary>
    /// Whether it runs too for the tenants that do not work and still have data: closed, suspended or archived. It is for a
    /// job that tidies what is kept, and never for one that does the work of a tenant.
    /// </summary>
    public bool IncludesClosed { get; set; }
}
