namespace Frappe.Platform.Application.Abstractions;

/// <summary>A request to read state. Declares exactly one authorization policy and has exactly one handler.</summary>
/// <typeparam name="T">The full result type: <c>Result&lt;TValue&gt;</c>.</typeparam>
public interface IQuery<T>;
