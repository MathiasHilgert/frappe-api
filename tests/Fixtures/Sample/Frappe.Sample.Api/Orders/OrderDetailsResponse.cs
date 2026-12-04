using Frappe.Sample.Application.Orders.GetOrder;

namespace Frappe.Sample.Api.Orders;

/// <summary>One order, as <c>GET /orders/{orderId}</c> answers it.</summary>
/// <param name="OrderId">The order.</param>
/// <param name="Lines">How many lines it has.</param>
/// <param name="IsCancelled">Whether it was cancelled.</param>
internal sealed record OrderDetailsResponse(Guid OrderId, int Lines, bool IsCancelled)
{
    public static OrderDetailsResponse From(OrderDetails order)
    {
        ArgumentNullException.ThrowIfNull(order);
        return new(order.Id, order.Lines, order.IsCancelled);
    }
}
