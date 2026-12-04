using Frappe.Results;

namespace Frappe.UseCases;

/// <summary>The port a caller takes to run a <typeparamref name="TCommand"/> that answers a <typeparamref name="TResult"/>.</summary>
/// <typeparam name="TCommand">The command.</typeparam>
/// <typeparam name="TResult">What the command answers on success.</typeparam>
public interface ICommandHandler<in TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    Task<Result<TResult>> Handle(TCommand command, CancellationToken cancellationToken);
}
