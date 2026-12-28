using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Command = Frappe.Businesses.Application.Support.EraseBusiness.EraseBusiness;

namespace Frappe.Businesses.Presentation.Support.EraseBusiness;

/// <summary>
/// <c>erase-business --tenant 0198... --reason "Asked on Monday" --by Eva</c>: deletes everything of one that is closed. It never
/// comes back.
/// </summary>
[OperatorCommand("erase-business", InTenant = true)]
internal sealed class EraseBusinessCommand(ICommandHandler<Command, Result> handler) : IOperatorCommand
{
    public IReadOnlyCollection<string> Options { get; } = [];

    public ValueTask<Result> Run(IReadOnlyDictionary<string, string> options, CancellationToken cancellationToken) =>
        handler.Handle(new(), cancellationToken);
}
