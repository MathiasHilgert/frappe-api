using Frappe.Businesses.Application.Closing;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Closing.CloseBusiness.CloseBusiness;

namespace Frappe.Businesses.Presentation.Closing.CloseBusiness;

internal sealed class CloseBusinessEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/closure",
                async Task<Results<Created<ClosureResponse>, ValidationProblem, ProblemHttpResult>> (
                    Guid businessId,
                    ICommandHandler<Command, Result<ClosureResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new(), cancellationToken);
                    return result.ToCreated(_ => $"/v1/businesses/{businessId}");
                }
            )
            .RequireIdempotency()
            .RequireRateLimiting(RateLimitPolicies.Mail)
            .WithMetadata(ProblemBody.Response(StatusCodes.Status409Conflict));
}
