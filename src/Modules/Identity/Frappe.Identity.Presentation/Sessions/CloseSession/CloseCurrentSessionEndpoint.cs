using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Identity.Application.Sessions.CloseSession.CloseSession;

namespace Frappe.Identity.Presentation.Sessions.CloseSession;

internal sealed class CloseCurrentSessionEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "/me/sessions/current",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new(SessionId: null), cancellationToken);
                    return result.ToNoContent();
                }
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status404NotFound));
}
