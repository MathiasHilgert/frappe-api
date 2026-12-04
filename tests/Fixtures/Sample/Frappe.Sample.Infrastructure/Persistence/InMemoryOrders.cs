using System.Collections.Concurrent;
using Frappe.Sample.Application.Abstractions;
using Frappe.Sample.Application.Orders.GetOrder;
using Frappe.Sample.Application.Orders.GetOrders;
using Frappe.Sample.Domain.Orders;

namespace Frappe.Sample.Infrastructure.Persistence;

/// <summary>The sample module's orders, kept in memory for the life of the application (the sample has no database).</summary>
/// <remarks>
/// A test fixture: every request gets the same stored <see cref="Order"/> instance, so it does not handle concurrent writes to
/// the same order (two concurrent cancels can both succeed).
/// </remarks>
internal sealed class InMemoryOrders : IOrderRepository, IOrderQueries
{
    private readonly ConcurrentDictionary<Guid, Order> _orders = new();

    public Task<Order?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(_orders.GetValueOrDefault(id));

    public Task SaveAsync(Order order, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(order);
        _orders[order.Id] = order;
        return Task.CompletedTask;
    }

    public Task<OrderList> GetOrdersAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new OrderList([.. _orders.Values.Select(order => new OrderSummary(order.Id, order.Lines.Count, order.IsCancelled))]));

    public Task<OrderDetails?> GetOrderAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(_orders.TryGetValue(id, out var order) ? new OrderDetails(order.Id, order.Lines.Count, order.IsCancelled) : null);
}
