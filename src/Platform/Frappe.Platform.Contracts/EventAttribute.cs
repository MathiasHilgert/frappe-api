namespace Frappe.Platform.Contracts;

/// <summary>Names an integration event by hand. Renaming the C# type never changes the contract.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class EventAttribute(string name) : Attribute
{
    /// <summary>The hand-written name, <c>module.entity.fact</c> in the past tense.</summary>
    public string Name { get; } = name;
}
