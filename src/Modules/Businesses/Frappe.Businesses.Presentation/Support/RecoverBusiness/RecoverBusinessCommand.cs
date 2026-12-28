using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Command = Frappe.Businesses.Application.Support.RecoverBusiness.RecoverBusiness;

namespace Frappe.Businesses.Presentation.Support.RecoverBusiness;

/// <summary>
/// <c>recover-business --tenant 0198... --reason "Asked on Monday" --by Eva</c>: opens one whose thirty days ended.
/// </summary>
[OperatorCommand("recover-business", InTenant = true)]
internal sealed class RecoverBusinessCommand(ICommandHandler<Command, Result> handler) : IOperatorCommand
{
    public IReadOnlyCollection<string> Options { get; } = [];

    public ValueTask<Result> Run(IReadOnlyDictionary<string, string> options, CancellationToken cancellationToken) =>
        handler.Handle(new(), cancellationToken);
}
