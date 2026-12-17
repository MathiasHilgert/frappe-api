namespace Frappe.Platform.Application.Abstractions;

/// <summary>A request to change state. Declares exactly one authorization policy and has exactly one handler.</summary>
/// <typeparam name="T">The full result type: <c>Result</c> or <c>Result&lt;TValue&gt;</c>.</typeparam>
public interface ICommand<T>;
