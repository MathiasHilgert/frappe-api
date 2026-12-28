using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Owners.LeaveBusiness.LeaveBusiness;

namespace Frappe.Businesses.Presentation.Owners.LeaveBusiness;

internal sealed class LeaveBusinessEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "/owners/me",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new(), cancellationToken);
                    return result.ToNoContent();
                }
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status409Conflict));
}
