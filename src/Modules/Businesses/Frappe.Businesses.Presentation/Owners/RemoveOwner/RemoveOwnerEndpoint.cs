using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Owners.RemoveOwner.RemoveOwner;

namespace Frappe.Businesses.Presentation.Owners.RemoveOwner;

internal sealed class RemoveOwnerEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "/owners/{personId:guid}",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    Guid personId,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new(new(personId)), cancellationToken);
                    return result.ToNoContent();
                }
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status409Conflict));
}
