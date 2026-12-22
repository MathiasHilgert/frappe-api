namespace Frappe.Platform.Application.Abstractions.Messaging;

/// <summary>The hand-written name of a module-private message. It never derives from the type name.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class InternalMessageAttribute(string name) : Attribute
{
    public string Name { get; } = name;

    /// <summary>
    /// Whether the message belongs to no tenant, such as a mail to somebody who has no business yet. It carries no
    /// language either: whoever handles it reads it from the row it is about.
    /// </summary>
    public bool IsGlobal { get; init; }
}
