using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Domain;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Widgets.Application.Widgets.DeleteTranslation.DeleteTranslation;

namespace Frappe.Widgets.Presentation.Widgets.DeleteTranslation;

internal sealed class DeleteTranslationEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "/widgets/{widgetId}/description/translations/{language}",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    WidgetId widgetId,
                    string language,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var v = new RequestValidator();
                    var to = v.Field("language", Locale.Create(language));
                    var command = v.Build(() => new Command(widgetId, to));
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToNoContent();
                }
            )
            .WithIfMatch();
}
