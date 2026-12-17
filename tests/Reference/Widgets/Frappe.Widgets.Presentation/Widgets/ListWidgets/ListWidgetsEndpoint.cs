using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Widgets.ListWidgets;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Widgets.Application.Widgets.ListWidgets.ListWidgets;

namespace Frappe.Widgets.Presentation.Widgets.ListWidgets;

internal sealed class ListWidgetsEndpoint : IEndpoint
{
    /// <summary>The fields this list sorts by; the first is the default order.</summary>
    private static readonly string[] SortableBy = ["createdAt"];

    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/widgets",
            async Task<Results<Ok<CursorPage<WidgetSummary>>, ValidationProblem, ProblemHttpResult>> (
                string? status,
                string? sort,
                int? limit,
                string? cursor,
                IQueryHandler<Query, Result<CursorPage<WidgetSummary>>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var v = new RequestValidator();
                var state = v.Choice<WidgetStatus>("status", status);
                var order = v.Query(SortField.Parse(sort, SortableBy));
                var page = v.Query(PageRequest.Create(limit, cursor));
                var query = v.Build(() => new Query(state, page, order[0].Descending));
                if (query.IsFailure)
                    return query.ToValidationProblem();

                var result = await handler.Handle(query.Value, cancellationToken);
                return result.ToOk();
            }
        );
}
