using Frappe.Businesses.Application.Support.ShowBusiness;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Query = Frappe.Businesses.Application.Support.ShowBusiness.ShowBusiness;

namespace Frappe.Businesses.Presentation.Support.ShowBusiness;

/// <summary>
/// <c>show-business --tenant 0198... --reason "Called on Monday" --by Eva | jq</c>: how it is, who owns it and, once it was
/// erased, who still keeps something.
/// </summary>
[OperatorCommand("show-business", InTenant = true)]
internal sealed class ShowBusinessCommand(IQueryHandler<Query, Result<BusinessFile>> handler, IOperatorOutput output)
    : IOperatorCommand
{
    public IReadOnlyCollection<string> Options { get; } = [];

    public async ValueTask<Result> Run(IReadOnlyDictionary<string, string> options, CancellationToken cancellationToken)
    {
        var found = await handler.Handle(new(), cancellationToken);
        if (found.IsFailure)
            return found.Error;

        SupportLines.Write(output, found.Value);
        return Result.Success;
    }
}
