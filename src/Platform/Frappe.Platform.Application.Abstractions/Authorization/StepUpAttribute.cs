namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>Requires re-authentication, next to the message's policy.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class StepUpAttribute : Attribute;
