namespace Frappe.Platform.Domain;

/// <summary>
/// The permission that shows what the audit kept of an aggregate, before and after. Whoever reads the audit of a tenant
/// without it sees that it changed, and not from what to what: reading the audit is no way around the permissions of a
/// module. An aggregate of a tenant always says it.
/// </summary>
/// <param name="permission">The hand-written permission name, <c>module.entity.verb</c>: the one that shows the thing itself.</param>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AuditReadByAttribute(string permission) : Attribute
{
    public string Permission { get; } = permission;
}
