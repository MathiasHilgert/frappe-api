using Frappe.Businesses.Application.Invitations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Invitations.SendInvitationAgain.SendInvitationAgain;

namespace Frappe.Businesses.Presentation.Invitations.SendInvitationAgain;

internal sealed class SendInvitationAgainEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/owner-invitations/{invitationId:guid}/links",
                async Task<Results<Accepted<SentInvitation>, ValidationProblem, ProblemHttpResult>> (
                    Guid invitationId,
                    ICommandHandler<Command, Result<SentInvitation>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new(new(invitationId)), cancellationToken);
                    return result.ToAcceptedValue();
                }
            )
            .RequireRateLimiting(RateLimitPolicies.Mail)
            .WithMetadata(ProblemBody.Response(StatusCodes.Status409Conflict));
}
