namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// A permission some module names: a message that asks for it, whole or for a part of what it answers, or an aggregate whose
/// history it shows. The platform owns only the names.
/// </summary>
public sealed record PermissionDescriptor(string Name, string Module, string Entity, string Verb);
