using Frappe.Endpoints;
using Frappe.Sample.Api.Orders;
using Frappe.Sample.Application.Orders.CancelOrder;
using Frappe.Sample.Application.Orders.GetOrder;
using Frappe.Sample.Application.Orders.GetOrders;
using Frappe.Sample.Application.Orders.PlaceOrder;
using Frappe.Sample.Contracts;
using Frappe.UseCases;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Frappe.Sample.Api;

/// <summary>The sample module's routes (S2).</summary>
public static class SampleEndpoints
{
    /// <summary>Maps the sample module's routes on <paramref name="routes"/>.</summary>
    public static IEndpointRouteBuilder MapSample(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        routes.MapGet("/sample", () => TypedResults.Ok(new SampleGreeting("Hello from the sample module."))).AllowAnonymous();
        var orders = routes.MapGroup(string.Empty).AllowAnonymous();
        orders.MapPost("/orders", PlaceOrder);
        orders.MapPost("/orders/{orderId:guid}/cancel", CancelOrder);
        orders.MapGet("/orders", GetOrders);
        orders.MapGet("/orders/{orderId:guid}", GetOrder);
        return routes;
    }

    private static async Task<IResult> PlaceOrder(
        PlaceOrderRequest request, ICommandHandler<PlaceOrderCommand, Guid> handler, CancellationToken cancellationToken)
    {
        var placed = await handler.Handle(request.ToCommand(), cancellationToken);
        return placed.ToCreated(orderId => $"/orders/{orderId}", PlacedOrderResponse.From);
    }

    private static async Task<IResult> CancelOrder(
        Guid orderId, ICommandHandler<CancelOrderCommand> handler, CancellationToken cancellationToken)
    {
        var cancelled = await handler.Handle(new CancelOrderCommand(orderId), cancellationToken);
        return cancelled.ToHttpResult();
    }

    private static async Task<IResult> GetOrders(IQueryHandler<GetOrdersQuery, OrderList> handler, CancellationToken cancellationToken)
    {
        var orders = await handler.Handle(new GetOrdersQuery(), cancellationToken);
        return orders.ToHttpResult(OrdersResponse.From);
    }

    private static async Task<IResult> GetOrder(
        Guid orderId, IQueryHandler<GetOrderQuery, OrderDetails> handler, CancellationToken cancellationToken)
    {
        var order = await handler.Handle(new GetOrderQuery(orderId), cancellationToken);
        return order.ToHttpResult(OrderDetailsResponse.From);
    }
}
