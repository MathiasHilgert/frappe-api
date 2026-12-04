using Frappe.UseCases;

namespace Frappe.Sample.Application.Orders.GetOrders;

/// <summary>Reads every order.</summary>
internal sealed record GetOrdersQuery : IQuery<OrderList>;
