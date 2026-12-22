using Frappe.Identity.Application.Registrations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Identity.Application.Registrations.SendRegistrationCode.SendRegistrationCode;

namespace Frappe.Identity.Presentation.Registrations.SendRegistrationCode;

internal sealed class SendRegistrationCodeEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/registrations/{registrationId:guid}/codes",
                async Task<Results<Accepted<RegistrationResponse>, ValidationProblem, ProblemHttpResult>> (
                    Guid registrationId,
                    ICommandHandler<Command, Result<RegistrationResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new(new(registrationId)), cancellationToken);
                    return result.ToAcceptedValue();
                }
            )
            .RequireRateLimiting(RateLimitPolicies.Strict)
            .WithMetadata(
                ProblemBody.Response(StatusCodes.Status404NotFound),
                ProblemBody.Response(StatusCodes.Status409Conflict)
            );
}
