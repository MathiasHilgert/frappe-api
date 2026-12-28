using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Widgets.Application.Widgets.ArchiveWidget.ArchiveWidget;

namespace Frappe.Widgets.Presentation.Widgets.ArchiveWidget;

internal sealed class ArchiveWidgetEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/widgets/{widgetId}/archival",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    WidgetId widgetId,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new Command(widgetId), cancellationToken);
                    return result.ToNoContent();
                }
            )
            .WithIfMatch();
}
