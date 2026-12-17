namespace Frappe.Platform.Contracts;

/// <summary>Names an asynchronous command by hand. Renaming the C# type never changes the contract.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class CommandAttribute(string name) : Attribute
{
    /// <summary>The hand-written name, <c>module.entity.verb</c>.</summary>
    public string Name { get; } = name;
}
