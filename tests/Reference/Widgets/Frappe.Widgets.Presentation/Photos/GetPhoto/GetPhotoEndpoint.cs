using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Photos.GetPhoto;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Widgets.Application.Photos.GetPhoto.GetPhoto;

namespace Frappe.Widgets.Presentation.Photos.GetPhoto;

internal sealed class GetPhotoEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/widgets/{widgetId}/photo",
            async Task<Results<Ok<PhotoResponse>, ValidationProblem, ProblemHttpResult>> (
                WidgetId widgetId,
                IQueryHandler<Query, Result<PhotoResponse>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new Query(widgetId), cancellationToken);
                return result.ToOk();
            }
        );
}
