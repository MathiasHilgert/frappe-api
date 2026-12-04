using Frappe.Results;

namespace Frappe.UseCases;

/// <summary>The port a caller takes to run a <typeparamref name="TCommand"/> that answers no value.</summary>
/// <typeparam name="TCommand">The command.</typeparam>
public interface ICommandHandler<in TCommand>
    where TCommand : ICommand
{
    Task<Result> Handle(TCommand command, CancellationToken cancellationToken);
}
