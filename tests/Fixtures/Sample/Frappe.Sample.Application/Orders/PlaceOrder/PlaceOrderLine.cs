namespace Frappe.Sample.Application.Orders.PlaceOrder;

/// <summary>One line of the order to place.</summary>
/// <param name="Product">The product ordered.</param>
/// <param name="Quantity">How many of it.</param>
internal sealed record PlaceOrderLine(string Product, int Quantity);
