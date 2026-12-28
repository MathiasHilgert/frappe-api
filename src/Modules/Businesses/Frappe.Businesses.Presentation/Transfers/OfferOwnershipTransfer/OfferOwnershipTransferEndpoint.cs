using Frappe.Businesses.Application.Transfers;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Transfers.OfferOwnershipTransfer.OfferOwnershipTransfer;

namespace Frappe.Businesses.Presentation.Transfers.OfferOwnershipTransfer;

internal sealed class OfferOwnershipTransferEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/ownership-transfer",
                async Task<Results<Created<OwnershipTransferResponse>, ValidationProblem, ProblemHttpResult>> (
                    Guid businessId,
                    OfferOwnershipTransferRequest request,
                    ICommandHandler<Command, Result<OwnershipTransferResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = request.ToCommand();
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToCreated(_ => $"/v1/businesses/{businessId}");
                }
            )
            .RequireIdempotency()
            .RequireRateLimiting(RateLimitPolicies.Mail)
            .WithMetadata(ProblemBody.Response(StatusCodes.Status409Conflict));
}
