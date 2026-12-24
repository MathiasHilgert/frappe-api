namespace Frappe.Platform.Domain;

/// <summary>
/// Leaves an aggregate, or one of its properties, out of the audit. Everything else is recorded by itself, so this is the
/// exception and says why: whoever investigates one day finds nothing here.
/// </summary>
/// <param name="reason">Why nobody will miss it.</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property, Inherited = false)]
public sealed class NotAuditedAttribute(string reason) : Attribute
{
    public string Reason { get; } = reason;
}
