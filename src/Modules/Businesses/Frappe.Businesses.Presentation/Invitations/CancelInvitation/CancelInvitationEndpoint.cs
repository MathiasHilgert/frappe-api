using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Invitations.CancelInvitation.CancelInvitation;

namespace Frappe.Businesses.Presentation.Invitations.CancelInvitation;

internal sealed class CancelInvitationEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapDelete(
            "/owner-invitations/{invitationId:guid}",
            async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                Guid invitationId,
                ICommandHandler<Command, Result> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new(new(invitationId)), cancellationToken);
                return result.ToNoContent();
            }
        );
}
