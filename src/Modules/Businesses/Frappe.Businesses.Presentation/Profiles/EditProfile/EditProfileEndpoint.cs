using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Profiles.EditProfile.EditProfile;

namespace Frappe.Businesses.Presentation.Profiles.EditProfile;

internal sealed class EditProfileEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPatch(
                "/profile",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    EditProfileRequest request,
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
            .RequireIfMatch();
}
