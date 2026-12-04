using Frappe.Results;
using Frappe.Sample.Domain.Orders;

namespace Frappe.Sample.UnitTests;

/// <summary>Test data with fixed values (TEST-09).</summary>
internal static class Given
{
    public static readonly Guid OrderId = Guid.Parse("0193a1b2-0000-7000-8000-000000000001");

    public static Order PlacedOrder() => Order.Place(OrderId, [new OrderLine("coffee", 2)]).Value;

    public static Order CancelledOrder()
    {
        var order = PlacedOrder();
        _ = order.Cancel();
        return order;
    }

    public static IReadOnlyList<Error> ErrorsOf<T>(Result<T> result) => result is Failure failure ? failure.Errors : [];
}
