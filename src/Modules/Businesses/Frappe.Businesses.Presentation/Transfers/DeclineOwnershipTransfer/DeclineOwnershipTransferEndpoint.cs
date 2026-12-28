using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Transfers.DeclineOwnershipTransfer.DeclineOwnershipTransfer;

namespace Frappe.Businesses.Presentation.Transfers.DeclineOwnershipTransfer;

internal sealed class DeclineOwnershipTransferEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
            "/ownership-transfer/refusal",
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
