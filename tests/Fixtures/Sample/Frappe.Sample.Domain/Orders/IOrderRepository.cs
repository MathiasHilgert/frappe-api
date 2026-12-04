namespace Frappe.Sample.Domain.Orders;

/// <summary>Where the orders are kept.</summary>
internal interface IOrderRepository
{
    /// <summary>The order <paramref name="id"/>, or null when there is none.</summary>
    Task<Order?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Keeps <paramref name="order"/> as it is now.</summary>
    Task SaveAsync(Order order, CancellationToken cancellationToken);
}
