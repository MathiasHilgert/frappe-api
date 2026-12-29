namespace Frappe.Platform.Application.Abstractions;

/// <summary>
/// Says which aggregate the version is of that a caller sends in <c>If-Match</c>, on a command that reads or changes more than
/// one. What changes with that one has a version of its own, which the caller was not asked for.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public abstract class VersionOfAttribute(Type aggregate) : Attribute
{
    public Type Aggregate { get; } = aggregate;
}
