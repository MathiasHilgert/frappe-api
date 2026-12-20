using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Widgets.ListWidgetsInventory;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Widgets.Application.Widgets.ListWidgetsInventory.ListWidgetsInventory;

namespace Frappe.Widgets.Presentation.Widgets.ListWidgetsInventory;

internal sealed class ListWidgetsInventoryEndpoint : IEndpoint
{
    /// <summary>The fields this list sorts by; the first is the default order.</summary>
    private static readonly string[] SortableBy = ["name", "parts"];

    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/widgets/inventory",
            async Task<Results<Ok<OffsetPage<WidgetsInventoryItem>>, ValidationProblem, ProblemHttpResult>> (
                string? status,
                string? sort,
                int? page,
                int? pageSize,
                IQueryHandler<Query, Result<OffsetPage<WidgetsInventoryItem>>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var v = new RequestValidator();
                var state = v.Choice<WidgetStatus>("status", status);
                var order = v.Query(SortField.ParseOne(sort, SortableBy));
                var number = v.Query(OffsetRequest.Create(page, pageSize));
                var query = v.Build(() => new Query(state, number, order));
                if (query.IsFailure)
                    return query.ToValidationProblem();

                var result = await handler.Handle(query.Value, cancellationToken);
                return result.ToOk();
            }
        );
}
