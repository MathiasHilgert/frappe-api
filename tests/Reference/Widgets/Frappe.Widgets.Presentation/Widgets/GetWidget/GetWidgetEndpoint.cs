using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Widgets.GetWidget;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Widgets.Application.Widgets.GetWidget.GetWidget;

namespace Frappe.Widgets.Presentation.Widgets.GetWidget;

internal sealed class GetWidgetEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/widgets/{widgetId}",
            async Task<Results<Ok<WidgetResponse>, ValidationProblem, ProblemHttpResult>> (
                WidgetId widgetId,
                IQueryHandler<Query, Result<WidgetResponse>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new Query(widgetId), cancellationToken);
                return result.ToOk();
            }
        );
}
