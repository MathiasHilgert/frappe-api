namespace Frappe.Platform.Modules;

/// <summary>The one module that keeps the tenants. Only it maps the collection of all of them.</summary>
/// <param name="Module">The name of the module.</param>
public sealed record TenantOwner(string Module);
