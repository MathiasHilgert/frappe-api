using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Calibrations;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Widgets.Application.Calibrations.RequestCalibration.RequestCalibration;

namespace Frappe.Widgets.Presentation.Calibrations.RequestCalibration;

/// <summary>An external provider does the work, so the request is only accepted. The widget shows how it ends.</summary>
internal sealed class RequestCalibrationEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/widgets/{widgetId}/calibrations",
                async Task<Results<Accepted, ValidationProblem, ProblemHttpResult>> (
                    Guid businessId,
                    WidgetId widgetId,
                    ICommandHandler<Command, Result<CalibrationId>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new Command(widgetId), cancellationToken);
                    return result.ToAccepted(_ => $"/v1/businesses/{businessId}/widgets/{widgetId.Value}");
                }
            )
            .RequireIdempotency();
}
