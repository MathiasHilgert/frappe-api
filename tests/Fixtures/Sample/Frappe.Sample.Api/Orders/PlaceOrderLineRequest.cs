namespace Frappe.Sample.Api.Orders;

/// <summary>One line of a <see cref="PlaceOrderRequest"/>.</summary>
/// <param name="Product">The product ordered.</param>
/// <param name="Quantity">How many of it.</param>
internal sealed record PlaceOrderLineRequest(string Product, int Quantity);
