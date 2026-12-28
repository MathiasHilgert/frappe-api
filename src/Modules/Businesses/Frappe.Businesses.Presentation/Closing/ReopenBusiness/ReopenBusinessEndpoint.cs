using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Closing.ReopenBusiness.ReopenBusiness;

namespace Frappe.Businesses.Presentation.Closing.ReopenBusiness;

internal sealed class ReopenBusinessEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/reopening",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new(), cancellationToken);
                    return result.ToNoContent();
                }
            )
            .RequireRateLimiting(RateLimitPolicies.Mail)
            .WithMetadata(ProblemBody.Response(StatusCodes.Status409Conflict));
}
