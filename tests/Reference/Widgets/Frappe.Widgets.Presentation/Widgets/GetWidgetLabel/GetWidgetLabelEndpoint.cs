using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Widgets.GetWidgetLabel;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Widgets.Application.Widgets.GetWidgetLabel.GetWidgetLabel;

namespace Frappe.Widgets.Presentation.Widgets.GetWidgetLabel;

internal sealed class GetWidgetLabelEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/widgets/{widgetId}/label",
            async Task<Results<Ok<WidgetLabelResponse>, ValidationProblem, ProblemHttpResult>> (
                WidgetId widgetId,
                HttpResponse response,
                IQueryHandler<Query, Result<WidgetLabelResponse>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new Query(widgetId), cancellationToken);
                if (result is { IsSuccess: true, Value.Language: { } language })
                    response.Headers.ContentLanguage = language;

                return result.ToOk();
            }
        );
}
