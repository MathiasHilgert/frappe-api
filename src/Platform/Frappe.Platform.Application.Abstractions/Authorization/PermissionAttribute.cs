namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>The caller holds the named permission.</summary>
public sealed class PermissionAttribute(string name) : PolicyAttribute
{
    /// <summary>The hand-written permission name, <c>module.entity.verb</c>.</summary>
    public string Name { get; } = name;
}
