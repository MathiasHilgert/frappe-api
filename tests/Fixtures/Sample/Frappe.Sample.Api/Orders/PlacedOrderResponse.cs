namespace Frappe.Sample.Api.Orders;

/// <summary>What <c>POST /orders</c> answers.</summary>
/// <param name="OrderId">The order placed.</param>
internal sealed record PlacedOrderResponse(Guid OrderId)
{
    public static PlacedOrderResponse From(Guid orderId) => new(orderId);
}
