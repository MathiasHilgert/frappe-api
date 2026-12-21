using Frappe.Identity.Application.EmailChanges;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Identity.Application.EmailChanges.RequestEmailChange.RequestEmailChange;

namespace Frappe.Identity.Presentation.EmailChanges.RequestEmailChange;

internal sealed class RequestEmailChangeEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/me/email-changes",
                async Task<Results<Accepted<EmailChangeResponse>, ValidationProblem, ProblemHttpResult>> (
                    RequestEmailChangeRequest request,
                    ICommandHandler<Command, Result<EmailChangeResponse>> handler,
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
            .WithMetadata(
                ProblemBody.Response(StatusCodes.Status403Forbidden),
                ProblemBody.Response(StatusCodes.Status404NotFound),
                ProblemBody.Response(StatusCodes.Status422UnprocessableEntity)
            );
}
