using Frappe.Sample.Application.Orders.PlaceOrder;

namespace Frappe.Sample.Api.Orders;

/// <summary>The body of <c>POST /orders</c>.</summary>
/// <param name="Lines">The lines ordered.</param>
internal sealed record PlaceOrderRequest(IReadOnlyList<PlaceOrderLineRequest?>? Lines)
{
    public PlaceOrderCommand ToCommand() =>
        new([.. (Lines ?? []).OfType<PlaceOrderLineRequest>().Select(line => new PlaceOrderLine(line.Product, line.Quantity))]);
}
