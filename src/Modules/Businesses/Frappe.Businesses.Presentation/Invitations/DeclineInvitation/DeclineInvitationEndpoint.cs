using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Invitations.DeclineInvitation.DeclineInvitation;

namespace Frappe.Businesses.Presentation.Invitations.DeclineInvitation;

internal sealed class DeclineInvitationEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/me/owner-invitations/{invitationId:guid}/refusal",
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
            .WithMetadata(
                ProblemBody.Response(StatusCodes.Status403Forbidden),
                ProblemBody.Response(StatusCodes.Status404NotFound)
            );
}
