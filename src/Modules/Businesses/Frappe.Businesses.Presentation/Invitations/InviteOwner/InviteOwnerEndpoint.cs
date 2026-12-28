using Frappe.Businesses.Application.Invitations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Invitations.InviteOwner.InviteOwner;

namespace Frappe.Businesses.Presentation.Invitations.InviteOwner;

internal sealed class InviteOwnerEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/owner-invitations",
                async Task<Results<Created<SentInvitation>, ValidationProblem, ProblemHttpResult>> (
                    Guid businessId,
                    InviteOwnerRequest request,
                    ICommandHandler<Command, Result<SentInvitation>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = request.ToCommand();
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToCreated(sent => $"/v1/businesses/{businessId}/owner-invitations/{sent.Id}");
                }
            )
            .RequireIdempotency()
            .RequireRateLimiting(RateLimitPolicies.Mail)
            .WithMetadata(ProblemBody.Response(StatusCodes.Status409Conflict));
}
