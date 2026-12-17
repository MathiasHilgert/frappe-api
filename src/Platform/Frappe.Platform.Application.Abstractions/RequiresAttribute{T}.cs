namespace Frappe.Platform.Application.Abstractions;

/// <summary>
/// Declares a dependency the message cannot run without. When it is Degradable and down, the platform fails
/// fast with <c>Unavailable</c> before the handler runs.
/// </summary>
/// <typeparam name="T">The port of the required dependency.</typeparam>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class RequiresAttribute<T> : Attribute
    where T : class;
