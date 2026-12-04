using Frappe.Sample.Domain.Orders;

namespace Frappe.Sample.UnitTests.Fakes;

/// <summary>An <see cref="IOrderRepository"/> over a dictionary; <see cref="Saved"/> holds every order saved, in order.</summary>
internal sealed class FakeOrderRepository : IOrderRepository
{
    private readonly Dictionary<Guid, Order> _orders = [];

    public List<Order> Saved { get; } = [];

    public FakeOrderRepository With(Order order)
    {
        _orders[order.Id] = order;
        return this;
    }

    public Task<Order?> FindAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(_orders.GetValueOrDefault(id));

    public Task SaveAsync(Order order, CancellationToken cancellationToken)
    {
        _orders[order.Id] = order;
        Saved.Add(order);
        return Task.CompletedTask;
    }
}
