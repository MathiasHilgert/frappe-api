using Frappe.Results;
using Frappe.Sample.Application.Abstractions;
using Frappe.UseCases;

namespace Frappe.Sample.Application.Orders.GetOrders;

internal sealed class GetOrdersQueryHandler(IOrderQueries queries) : IQueryHandler<GetOrdersQuery, OrderList>
{
    public async Task<Result<OrderList>> Handle(GetOrdersQuery query, CancellationToken cancellationToken) =>
        await queries.GetOrdersAsync(cancellationToken);
}
