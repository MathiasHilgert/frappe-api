using Frappe.Results;
using Frappe.Sample.Application.Abstractions;
using Frappe.UseCases;

namespace Frappe.Sample.Application.Orders.GetOrder;

internal sealed class GetOrderQueryHandler(IOrderQueries queries) : IQueryHandler<GetOrderQuery, OrderDetails>
{
    public async Task<Result<OrderDetails>> Handle(GetOrderQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var order = await queries.GetOrderAsync(query.OrderId, cancellationToken);
        return order is null ? new NotFoundError("sample.order.not_found", ("orderId", query.OrderId)) : order;
    }
}
