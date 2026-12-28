namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// A permission some module names: a message that asks for it, whole or for a part of what it answers, or an aggregate whose
/// history it shows. The platform owns only the names.
/// </summary>
/// <param name="Name">The whole name: <c>module.entity.verb</c>.</param>
/// <param name="Module">The module that names it.</param>
/// <param name="Entity">What it is about.</param>
/// <param name="Verb">What it lets do.</param>
/// <param name="IsToLook">Whether something that only looks asks for it: a query, or the history of an aggregate.</param>
public sealed record PermissionDescriptor(string Name, string Module, string Entity, string Verb, bool IsToLook);
