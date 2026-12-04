namespace Frappe.Sample.Domain.Orders;

/// <summary>One line of an <see cref="Order"/>.</summary>
/// <param name="Product">The product ordered.</param>
/// <param name="Quantity">How many of it, at least one.</param>
internal sealed record OrderLine(string Product, int Quantity);
