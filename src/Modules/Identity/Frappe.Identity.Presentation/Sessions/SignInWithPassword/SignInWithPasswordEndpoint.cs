using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Sessions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Identity.Application.Sessions.SignInWithPassword.SignInWithPassword;

namespace Frappe.Identity.Presentation.Sessions.SignInWithPassword;

internal sealed class SignInWithPasswordEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/sessions/password",
                async Task<Results<Created<SessionResponse>, ValidationProblem, ProblemHttpResult>> (
                    SignInWithPasswordRequest request,
                    HttpContext http,
                    ICommandHandler<Command, Result<SessionResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var device = DeviceName.Of(RequestDevice.Of(http.Request.Headers.UserAgent));
                    var command = request.ToCommand(device, new(RequestOrigin.Of(http)));
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToCreated(session => $"/v1/me/sessions/{session.SessionId}");
                }
            )
            .RequireRateLimiting(RateLimitPolicies.Strict)
            .WithMetadata(ProblemBody.Response(StatusCodes.Status422UnprocessableEntity));
}
