using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Widgets.Application.Ledger.RequestInspection.RequestInspection;

namespace Frappe.Widgets.Presentation.Ledger.RequestInspection;

/// <summary>
/// Long-running work: the request is accepted and the inspection happens later, in the Worker. The Location is
/// the widget itself, whose ledger shows the inspection once it is done.
/// </summary>
internal sealed class RequestInspectionEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/widgets/{widgetId}/inspections",
                async Task<Results<Accepted, ValidationProblem, ProblemHttpResult>> (
                    Guid businessId,
                    WidgetId widgetId,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new Command(widgetId), cancellationToken);
                    return result.ToAccepted($"/v1/businesses/{businessId}/widgets/{widgetId.Value}");
                }
            )
            .RequireIdempotency();
}
