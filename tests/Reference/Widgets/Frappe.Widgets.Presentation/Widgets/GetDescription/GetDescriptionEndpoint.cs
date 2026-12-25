using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Widgets.GetDescription;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Widgets.Application.Widgets.GetDescription.GetDescription;

namespace Frappe.Widgets.Presentation.Widgets.GetDescription;

internal sealed class GetDescriptionEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/widgets/{widgetId}/description",
            async Task<Results<Ok<DescriptionResponse>, ValidationProblem, ProblemHttpResult>> (
                WidgetId widgetId,
                IQueryHandler<Query, Result<DescriptionResponse>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new Query(widgetId), cancellationToken);
                return result.ToOk();
            }
        );
}
