using Frappe.Results;
using Frappe.Sample.Application.Orders.GetOrder;
using Frappe.Sample.Application.Orders.GetOrders;
using Frappe.Sample.UnitTests.Fakes;

namespace Frappe.Sample.UnitTests.Application;

/// <summary>S11: the query answers the order its queries port reads, or not found.</summary>
public sealed class GetOrderQueryHandlerTests
{
    [Test]
    public async Task Getting_an_order_answers_what_the_queries_read()
    {
        // Arrange
        var details = new OrderDetails(Given.OrderId, 1, IsCancelled: false);
        var handler = new GetOrderQueryHandler(new FakeOrderQueries(new OrderList([]), details));

        // Act
        var order = await handler.Handle(new GetOrderQuery(Given.OrderId), CancellationToken.None);

        // Assert
        await Assert.That(order is OrderDetails answered && answered == details).IsTrue();
    }

    [Test]
    public async Task Getting_an_unknown_order_answers_not_found()
    {
        // Arrange
        var handler = new GetOrderQueryHandler(new FakeOrderQueries(new OrderList([])));

        // Act
        var order = await handler.Handle(new GetOrderQuery(Given.OrderId), CancellationToken.None);

        // Assert
        await Assert.That(Given.ErrorsOf(order).Select(error => (error is NotFoundError, error.Code)))
            .IsEquivalentTo([(true, "sample.order.not_found")]);
    }
}
