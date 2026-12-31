using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Branches.Application.Branches.HideAddress.HideAddress;

namespace Frappe.Branches.Presentation.Branches.HideAddress;

internal sealed class HideAddressEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapDelete(
            "/branches/{branchId}/address-publication",
            async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                BranchId branchId,
                ICommandHandler<Command, Result> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new Command(branchId), cancellationToken);
                return result.ToNoContent();
            }
        );
}
