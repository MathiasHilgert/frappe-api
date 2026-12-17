namespace Frappe.Platform.Application.Abstractions.Messaging;

/// <summary>The hand-written name of a module-private message. It never derives from the type name.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class InternalMessageAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}
