using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Widgets.Application.Photos.AttachPhoto.AttachPhoto;

namespace Frappe.Widgets.Presentation.Photos.AttachPhoto;

internal sealed class AttachPhotoEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPut(
            "/widgets/{widgetId}/photo/{photoId}",
            async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                WidgetId widgetId,
                PhotoId photoId,
                ICommandHandler<Command, Result> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new Command(widgetId, photoId), cancellationToken);
                return result.ToNoContent();
            }
        );
}
