using Frappe.Results;
using Frappe.Sample.Domain.Orders;
using Frappe.UseCases;

namespace Frappe.Sample.Application.Orders.CancelOrder;

internal sealed class CancelOrderCommandHandler(IOrderRepository orders) : ICommandHandler<CancelOrderCommand>
{
    public async Task<Result> Handle(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var order = await orders.FindAsync(command.OrderId, cancellationToken);
        if (order is null)
        {
            return new NotFoundError("sample.order.not_found", ("orderId", command.OrderId));
        }

        if (order.Cancel() is Failure failure)
        {
            return failure;
        }

        await orders.SaveAsync(order, cancellationToken);
        return Result.Success();
    }
}
