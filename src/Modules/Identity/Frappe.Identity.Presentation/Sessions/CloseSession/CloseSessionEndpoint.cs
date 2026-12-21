using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Identity.Application.Sessions.CloseSession.CloseSession;

namespace Frappe.Identity.Presentation.Sessions.CloseSession;

internal sealed class CloseSessionEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "/me/sessions/{sessionId:guid}",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    Guid sessionId,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new(new(sessionId)), cancellationToken);
                    return result.ToNoContent();
                }
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status404NotFound));
}
