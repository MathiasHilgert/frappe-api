namespace Frappe.Platform.Application.Abstractions;

/// <summary>
/// The single handler of a command. Triggers inject it directly; the platform opens, authorizes and commits the
/// unit of work around it.
/// </summary>
/// <typeparam name="TCommand">The command handled.</typeparam>
/// <typeparam name="T">The full result type: <c>Result</c> or <c>Result&lt;TValue&gt;</c>.</typeparam>
public interface ICommandHandler<in TCommand, T>
    where TCommand : ICommand<T>
{
    ValueTask<T> Handle(TCommand command, CancellationToken cancellationToken);
}
