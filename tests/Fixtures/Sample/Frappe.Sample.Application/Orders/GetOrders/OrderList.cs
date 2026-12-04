namespace Frappe.Sample.Application.Orders.GetOrders;

/// <summary>The orders, as <see cref="GetOrdersQuery"/> answers them.</summary>
/// <param name="Orders">One summary per order.</param>
internal sealed record OrderList(IReadOnlyList<OrderSummary> Orders);
