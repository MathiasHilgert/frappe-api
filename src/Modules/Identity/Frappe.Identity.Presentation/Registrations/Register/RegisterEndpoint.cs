using Frappe.Identity.Application.Registrations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Identity.Application.Registrations.Register.Register;

namespace Frappe.Identity.Presentation.Registrations.Register;

internal sealed class RegisterEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/registrations",
                async Task<Results<Accepted<RegistrationResponse>, ValidationProblem, ProblemHttpResult>> (
                    RegisterRequest request,
                    ICommandHandler<Command, Result<RegistrationResponse>> handler,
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
            .RequireRateLimiting(RateLimitPolicies.Strict)
            .WithMetadata(ProblemBody.Response(StatusCodes.Status422UnprocessableEntity));
}
