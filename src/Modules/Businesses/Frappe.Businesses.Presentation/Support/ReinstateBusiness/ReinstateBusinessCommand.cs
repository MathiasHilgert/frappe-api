using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Command = Frappe.Businesses.Application.Support.ReinstateBusiness.ReinstateBusiness;

namespace Frappe.Businesses.Presentation.Support.ReinstateBusiness;

/// <summary>
/// <c>reinstate-business --tenant 0198... --reason "The name is theirs" --by Eva</c>: lifts the suspension.
/// </summary>
[OperatorCommand("reinstate-business", InTenant = true)]
internal sealed class ReinstateBusinessCommand(ICommandHandler<Command, Result> handler) : IOperatorCommand
{
    public IReadOnlyCollection<string> Options { get; } = [];

    public ValueTask<Result> Run(IReadOnlyDictionary<string, string> options, CancellationToken cancellationToken) =>
        handler.Handle(new(), cancellationToken);
}
