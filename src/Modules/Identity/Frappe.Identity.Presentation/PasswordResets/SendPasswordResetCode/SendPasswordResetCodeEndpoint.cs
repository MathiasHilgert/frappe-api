using Frappe.Identity.Application.PasswordResets;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Identity.Application.PasswordResets.SendPasswordResetCode.SendPasswordResetCode;

namespace Frappe.Identity.Presentation.PasswordResets.SendPasswordResetCode;

internal sealed class SendPasswordResetCodeEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/password-resets/{passwordResetId:guid}/codes",
                async Task<Results<Accepted<PasswordResetResponse>, ValidationProblem, ProblemHttpResult>> (
                    Guid passwordResetId,
                    ICommandHandler<Command, Result<PasswordResetResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new(new(passwordResetId)), cancellationToken);
                    return result.ToAcceptedValue();
                }
            )
            .RequireRateLimiting(RateLimitPolicies.Strict)
            .WithMetadata(
                ProblemBody.Response(StatusCodes.Status404NotFound),
                ProblemBody.Response(StatusCodes.Status409Conflict)
            );
}
