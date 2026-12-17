namespace Frappe.Platform.Messaging;

/// <summary>Retries an error code, for an event that may arrive before the entity it refers to exists.</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class RetryOnAttribute(string code) : Attribute
{
    public string Code { get; } = code;
}
