using Frappe.Sample.Application.Orders.GetOrders;

namespace Frappe.Sample.Api.Orders;

/// <summary>What <c>GET /orders</c> answers.</summary>
/// <param name="Orders">One entry per order.</param>
internal sealed record OrdersResponse(IReadOnlyList<OrderResponse> Orders)
{
    public static OrdersResponse From(OrderList orders)
    {
        ArgumentNullException.ThrowIfNull(orders);
        return new([.. orders.Orders.Select(OrderResponse.From)]);
    }
}
