using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Identity.Application.Sessions.CloseOtherSessions.CloseOtherSessions;

namespace Frappe.Identity.Presentation.Sessions.CloseOtherSessions;

internal sealed class CloseOtherSessionsEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapDelete(
            "/me/sessions",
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
