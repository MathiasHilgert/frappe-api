using Frappe.Identity.Application.PasswordResets;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Identity.Application.PasswordResets.RequestPasswordReset.RequestPasswordReset;

namespace Frappe.Identity.Presentation.PasswordResets.RequestPasswordReset;

internal sealed class RequestPasswordResetEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/password-resets",
                async Task<Results<Accepted<PasswordResetResponse>, ValidationProblem, ProblemHttpResult>> (
                    RequestPasswordResetRequest request,
                    ICommandHandler<Command, Result<PasswordResetResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = request.ToCommand();
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToAcceptedValue();
                }
            )
            .RequireRateLimiting(RateLimitPolicies.Strict);
}
