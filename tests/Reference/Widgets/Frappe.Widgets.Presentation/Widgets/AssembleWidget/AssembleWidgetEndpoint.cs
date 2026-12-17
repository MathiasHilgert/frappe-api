using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Widgets.Application.Widgets.AssembleWidget.AssembleWidget;

namespace Frappe.Widgets.Presentation.Widgets.AssembleWidget;

internal sealed class AssembleWidgetEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/widgets",
                async Task<Results<Created<WidgetId>, ValidationProblem, ProblemHttpResult>> (
                    Guid businessId,
                    AssembleWidgetRequest request,
                    ICommandHandler<Command, Result<WidgetId>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = request.ToCommand();
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToCreated(id => $"/v1/businesses/{businessId}/widgets/{id.Value}");
                }
            )
            .RequireIdempotency();
}
