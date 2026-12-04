using Frappe.Sample.Application.Orders.GetOrder;
using Frappe.Sample.Application.Orders.GetOrders;

namespace Frappe.Sample.Application.Abstractions;

/// <summary>Reads the orders in the shape the queries answer.</summary>
internal interface IOrderQueries
{
    /// <summary>Every order, as a summary.</summary>
    Task<OrderList> GetOrdersAsync(CancellationToken cancellationToken);

    /// <summary>The order <paramref name="id"/>, or <see langword="null"/> when it does not exist.</summary>
    Task<OrderDetails?> GetOrderAsync(Guid id, CancellationToken cancellationToken);
}
