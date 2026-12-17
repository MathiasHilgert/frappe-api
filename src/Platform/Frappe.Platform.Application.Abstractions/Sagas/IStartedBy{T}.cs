namespace Frappe.Platform.Application.Abstractions.Sagas;

/// <summary>The message that starts a saga. A repeated start of the same saga is dropped.</summary>
/// <typeparam name="T">An integration event or a module-private message; never a domain event.</typeparam>
public interface IStartedBy<in T> : IHandles<T>
    where T : class;
