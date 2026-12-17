namespace Frappe.Platform.Messaging;

/// <summary>Counts an error code as success: the message is acknowledged and logged at debug.</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class AlreadyHandledAttribute(string code) : Attribute
{
    public string Code { get; } = code;
}
