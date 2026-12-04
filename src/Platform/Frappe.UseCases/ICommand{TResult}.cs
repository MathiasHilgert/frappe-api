using System.Diagnostics.CodeAnalysis;

namespace Frappe.UseCases;

/// <summary>
/// Marks a command that answers a <typeparamref name="TResult"/>: its handler implements
/// <see cref="ICommandHandler{TCommand, TResult}"/>.
/// </summary>
/// <typeparam name="TResult">What the command answers on success.</typeparam>
[SuppressMessage(
    "Major Code Smell",
    "S2326:Unused type parameters should be removed",
    Justification = "The handler port reads TResult from the marker's constraint.")]
public interface ICommand<TResult>;
