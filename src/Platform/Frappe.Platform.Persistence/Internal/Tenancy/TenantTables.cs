namespace Frappe.Platform.Persistence.Internal.Tenancy;

/// <summary>What the platform empties of a tenant in one schema.</summary>
/// <param name="Part">The module, or the platform itself.</param>
/// <param name="Statements">What deletes it, in order. <c>$1</c> is the tenant.</param>
internal sealed record TenantTables(string Part, IReadOnlyList<string> Statements);
