using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Sessions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset.ConfirmPasswordReset;

namespace Frappe.Identity.Presentation.PasswordResets.ConfirmPasswordReset;

internal sealed class ConfirmPasswordResetEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/password-resets/{passwordResetId:guid}/confirmation",
                async Task<Results<Created<SessionResponse>, ValidationProblem, ProblemHttpResult>> (
                    Guid passwordResetId,
                    ConfirmPasswordResetRequest request,
                    HttpRequest http,
                    ICommandHandler<Command, Result<SessionResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var device = DeviceName.Of(RequestDevice.Of(http.Headers.UserAgent));
                    var command = request.ToCommand(new(passwordResetId), device);
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToCreated(session => $"/v1/me/sessions/{session.SessionId}");
                }
            )
            .RequireRateLimiting(RateLimitPolicies.Strict)
            .WithMetadata(
                ProblemBody.Response(StatusCodes.Status404NotFound),
                ProblemBody.Response(StatusCodes.Status409Conflict),
                ProblemBody.Response(StatusCodes.Status422UnprocessableEntity)
            );
}
