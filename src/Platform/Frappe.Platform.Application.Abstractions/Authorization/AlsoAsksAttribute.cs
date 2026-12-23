namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// A permission the message can do without: its handler asks for it with <see cref="ICallerPermissions"/> and answers less
/// when the caller lacks it. It is here so that it can be granted. What the whole message needs is its policy.
/// </summary>
/// <param name="name">The hand-written permission name, <c>module.entity.verb</c>.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class AlsoAsksAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}
