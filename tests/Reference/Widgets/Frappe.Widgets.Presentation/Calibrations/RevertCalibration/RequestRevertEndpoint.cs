using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Calibrations;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Widgets.Application.Calibrations.RevertCalibration.RequestRevert;

namespace Frappe.Widgets.Presentation.Calibrations.RevertCalibration;

/// <summary>The manual reversal, for what nobody could confirm automatically.</summary>
internal sealed class RequestRevertEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/calibrations/{calibrationId}/reversal",
                async Task<Results<Accepted, ValidationProblem, ProblemHttpResult>> (
                    Guid businessId,
                    CalibrationId calibrationId,
                    ICommandHandler<Command, Result<WidgetId>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new Command(calibrationId), cancellationToken);
                    return result.ToAccepted(widget => $"/v1/businesses/{businessId}/widgets/{widget.Value}");
                }
            )
            .RequireIdempotency();
}
