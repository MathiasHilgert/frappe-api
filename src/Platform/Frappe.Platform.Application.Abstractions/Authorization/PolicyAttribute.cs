namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// The base of the closed set of authorization policies. Every command and query declares exactly one.
/// The constructor is not accessible outside this assembly, so no other policy kind can exist.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public abstract class PolicyAttribute : Attribute
{
    private protected PolicyAttribute() { }
}
