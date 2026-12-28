using Frappe.Media.Application;
using Frappe.Media.Application.Pictures.RequestPicture;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Media.Application.Pictures.RequestPicture.RequestPicture;

namespace Frappe.Media.Presentation.Pictures.RequestPicture;

internal sealed class RequestPictureEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/pictures",
                async Task<Results<Created<RequestedPicture>, ValidationProblem, ProblemHttpResult>> (
                    Guid businessId,
                    RequestPictureRequest request,
                    MediaSettings settings,
                    ICommandHandler<Command, Result<RequestedPicture>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = request.ToCommand(settings);
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToCreated(picture => $"/v1/businesses/{businessId}/pictures/{picture.Id}");
                }
            )
            .RequireIdempotency()
            .WithMetadata(ProblemBody.Response(StatusCodes.Status409Conflict));
}
