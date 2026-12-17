namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>A permission discovered from a <see cref="PermissionAttribute"/>. The platform owns only the names.</summary>
public sealed record PermissionDescriptor(string Name, string Module, string Entity, string Verb);
