using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Photos.RequestPhotoUpload;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Widgets.Application.Photos.RequestPhotoUpload.RequestPhotoUpload;

namespace Frappe.Widgets.Presentation.Photos.RequestPhotoUpload;

/// <summary>Nothing is created yet: a client that never uploads leaves nothing behind, so a retry needs no key.</summary>
internal sealed class RequestPhotoUploadEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
            "/widgets/{widgetId}/photo-uploads",
            async Task<Results<Ok<PhotoUploadResponse>, ValidationProblem, ProblemHttpResult>> (
                WidgetId widgetId,
                RequestPhotoUploadRequest request,
                ICommandHandler<Command, Result<PhotoUploadResponse>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var command = request.ToCommand(widgetId);
                if (command.IsFailure)
                    return command.ToValidationProblem();

                var result = await handler.Handle(command.Value, cancellationToken);
                return result.ToOk();
            }
        );
}
