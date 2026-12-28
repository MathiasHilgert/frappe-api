namespace Frappe.Platform.Persistence.Internal.Tenancy;

/// <summary>Something of a tenant that a module keeps out of its tables, and empties itself.</summary>
internal sealed record TenantPart(string Name);
