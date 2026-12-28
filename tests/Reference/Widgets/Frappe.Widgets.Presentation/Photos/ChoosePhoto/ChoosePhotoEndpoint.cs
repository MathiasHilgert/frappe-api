using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Widgets.Application.Photos.ChoosePhoto.ChoosePhoto;

namespace Frappe.Widgets.Presentation.Photos.ChoosePhoto;

internal sealed class ChoosePhotoEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPut(
            "/widgets/{widgetId}/photo",
            async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                WidgetId widgetId,
                ChoosePhotoRequest request,
                ICommandHandler<Command, Result> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(request.ToCommand(widgetId), cancellationToken);
                return result.ToNoContent();
            }
        );
}
