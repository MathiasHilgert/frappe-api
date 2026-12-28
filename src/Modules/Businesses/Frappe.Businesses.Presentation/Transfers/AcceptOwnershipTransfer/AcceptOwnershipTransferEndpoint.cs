using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Transfers.AcceptOwnershipTransfer.AcceptOwnershipTransfer;

namespace Frappe.Businesses.Presentation.Transfers.AcceptOwnershipTransfer;

internal sealed class AcceptOwnershipTransferEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
            "/ownership-transfer/acceptance",
            async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                ICommandHandler<Command, Result> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new(), cancellationToken);
                return result.ToNoContent();
            }
        );
}
