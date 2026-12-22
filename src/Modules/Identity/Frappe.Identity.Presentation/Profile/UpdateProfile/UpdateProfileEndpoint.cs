using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Identity.Application.Profile.UpdateProfile.UpdateProfile;

namespace Frappe.Identity.Presentation.Profile.UpdateProfile;

internal sealed class UpdateProfileEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPatch(
                "/me",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    UpdateProfileRequest request,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = request.ToCommand();
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToNoContent();
                }
            )
            .WithIfMatch()
            .WithMetadata(
                ProblemBody.Response(StatusCodes.Status404NotFound),
                ProblemBody.Response(StatusCodes.Status409Conflict)
            );
}
