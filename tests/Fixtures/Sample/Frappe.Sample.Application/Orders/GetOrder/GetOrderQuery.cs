using Frappe.UseCases;

namespace Frappe.Sample.Application.Orders.GetOrder;

/// <summary>Reads one order.</summary>
/// <param name="OrderId">The order to read.</param>
internal sealed record GetOrderQuery(Guid OrderId) : IQuery<OrderDetails>;
