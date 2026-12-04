using Frappe.Results;
using Frappe.Sample.Domain.Orders;
using Frappe.UseCases;

namespace Frappe.Sample.Application.Orders.PlaceOrder;

internal sealed class PlaceOrderCommandHandler(IOrderRepository orders) : ICommandHandler<PlaceOrderCommand, Guid>
{
    public async Task<Result<Guid>> Handle(PlaceOrderCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var placed = Order.Place(Guid.CreateVersion7(), [.. command.Lines.Select(line => new OrderLine(line.Product, line.Quantity))]);
        if (placed is Failure failure)
        {
            return failure;
        }

        var order = placed.Value;
        await orders.SaveAsync(order, cancellationToken);
        return order.Id;
    }
}
