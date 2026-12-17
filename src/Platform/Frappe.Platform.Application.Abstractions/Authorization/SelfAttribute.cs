namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>Only the caller's own data: the named property must hold the caller's id.</summary>
public sealed class SelfAttribute(string property) : PolicyAttribute
{
    /// <summary>The name of the message property that carries the subject's id.</summary>
    public string Property { get; } = property;
}
