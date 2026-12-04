using Frappe.Sample.Application.Orders.GetOrders;

namespace Frappe.Sample.Api.Orders;

/// <summary>One order of an <see cref="OrdersResponse"/>.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="Lines">How many lines it has.</param>
/// <param name="IsCancelled">Whether it was cancelled.</param>
internal sealed record OrderResponse(Guid OrderId, int Lines, bool IsCancelled)
{
    public static OrderResponse From(OrderSummary order)
    {
        ArgumentNullException.ThrowIfNull(order);
        return new(order.Id, order.Lines, order.IsCancelled);
    }
}
