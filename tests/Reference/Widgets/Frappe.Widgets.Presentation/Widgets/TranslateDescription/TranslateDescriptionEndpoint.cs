using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Widgets.TranslateDescription;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Widgets.Application.Widgets.TranslateDescription.TranslateDescription;

namespace Frappe.Widgets.Presentation.Widgets.TranslateDescription;

internal sealed class TranslateDescriptionEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
            "/widgets/{widgetId}/description/translations",
            async Task<Results<Ok<TranslatedDescription>, ValidationProblem, ProblemHttpResult>> (
                WidgetId widgetId,
                ICommandHandler<Command, Result<TranslatedDescription>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new Command(widgetId), cancellationToken);
                return result.ToOk();
            }
        );
}
