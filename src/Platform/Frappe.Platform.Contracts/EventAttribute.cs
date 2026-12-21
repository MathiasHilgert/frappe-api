namespace Frappe.Platform.Contracts;

/// <summary>Names an integration event by hand. Renaming the C# type never changes the contract.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class EventAttribute(string name) : Attribute
{
    /// <summary>The hand-written name, <c>module.entity.fact</c> in the past tense.</summary>
    public string Name { get; } = name;

    /// <summary>
    /// The event is about data that belongs to no tenant, such as a catalogue every business reads: it travels with
    /// no tenant and its subscribers run in none. An event that does not say it belongs to one tenant.
    /// </summary>
    public bool IsGlobal { get; init; }
}
