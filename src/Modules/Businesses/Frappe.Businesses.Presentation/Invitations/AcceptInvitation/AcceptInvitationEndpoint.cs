using Frappe.Businesses.Application.Invitations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Invitations.AcceptInvitation.AcceptInvitation;

namespace Frappe.Businesses.Presentation.Invitations.AcceptInvitation;

internal sealed class AcceptInvitationEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/me/owner-invitations/{invitationId:guid}/acceptance",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    Guid invitationId,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new(new(invitationId)), cancellationToken);
                    return result.ToNoContent();
                }
            )
            .WorksInFoundTenant(
                (InvitedCaller invited, TenantClue clue, CancellationToken token) =>
                    invited.BusinessOfAsync(new(clue.Id("invitationId")), new(clue.Caller), token)
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status409Conflict))
            .WithMetadata(ProblemBody.Response(StatusCodes.Status403Forbidden));
}
