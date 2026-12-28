using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Widgets.Application.Widgets.WriteTranslation.WriteTranslation;

namespace Frappe.Widgets.Presentation.Widgets.WriteTranslation;

internal sealed class WriteTranslationEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPut(
                "/widgets/{widgetId}/description/translations/{language}",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    WidgetId widgetId,
                    string language,
                    WriteTranslationRequest request,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = request.ToCommand(widgetId, language);
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToNoContent();
                }
            )
            .RequireIfMatch();
}
