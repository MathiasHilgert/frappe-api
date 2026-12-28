using Frappe.Platform.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using ValidationProblem = Frappe.Platform.Http.ValidationProblem;

namespace Frappe.Widgets.IntegrationTests.Deliveries;

/// <summary>A route of a business that somebody with no session calls, and that asks for a key.</summary>
internal sealed class AcceptDeliveryEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/widget-deliveries",
                async Task<Results<Created<Guid>, ValidationProblem, ProblemHttpResult>> (
                    AcceptDeliveryRequest request,
                    ICommandHandler<AcceptDelivery, Result<Guid>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new(WidgetName.Create(request.Parcel).Value), cancellationToken);
                    return result.ToCreated(id => $"/v1/widget-deliveries/{id}");
                }
            )
            .RequireIdempotency()
            .ExcludeFromDescription();
}
