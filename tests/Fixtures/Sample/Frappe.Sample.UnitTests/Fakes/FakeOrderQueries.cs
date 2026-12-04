using Frappe.Sample.Application.Abstractions;
using Frappe.Sample.Application.Orders.GetOrder;
using Frappe.Sample.Application.Orders.GetOrders;

namespace Frappe.Sample.UnitTests.Fakes;

/// <summary>An <see cref="IOrderQueries"/> that answers the list and the order it was given.</summary>
internal sealed class FakeOrderQueries(OrderList orders, OrderDetails? order = null) : IOrderQueries
{
    public Task<OrderList> GetOrdersAsync(CancellationToken cancellationToken) => Task.FromResult(orders);

    public Task<OrderDetails?> GetOrderAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(order?.Id == id ? order : null);
}
