using Frappe.Sample.Application.Orders.GetOrders;
using Frappe.Sample.UnitTests.Fakes;

namespace Frappe.Sample.UnitTests.Application;

/// <summary>S8: the query answers the list its queries port reads.</summary>
public sealed class GetOrdersQueryHandlerTests
{
    [Test]
    public async Task Getting_the_orders_answers_what_the_queries_read()
    {
        // Arrange
        var list = new OrderList([new OrderSummary(Given.OrderId, 1, IsCancelled: false)]);
        var handler = new GetOrdersQueryHandler(new FakeOrderQueries(list));

        // Act
        var orders = await handler.Handle(new GetOrdersQuery(), CancellationToken.None);

        // Assert
        await Assert.That(orders is OrderList answered && answered == list).IsTrue();
    }
}
