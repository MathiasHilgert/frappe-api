using Frappe.Results;
using Frappe.Sample.Application.Orders.PlaceOrder;
using Frappe.Sample.UnitTests.Fakes;

namespace Frappe.Sample.UnitTests.Application;

/// <summary>S8: placing an order saves it and answers its id, or reports every invalid line without saving.</summary>
public sealed class PlaceOrderCommandHandlerTests
{
    [Test]
    public async Task Placing_an_order_saves_it_and_answers_its_id()
    {
        // Arrange
        var orders = new FakeOrderRepository();
        var handler = new PlaceOrderCommandHandler(orders);

        // Act
        var placed = await handler.Handle(new PlaceOrderCommand([new PlaceOrderLine("coffee", 2)]), CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(orders.Saved).HasSingleItem();
            await Assert.That(placed is Guid id && id == orders.Saved[0].Id).IsTrue();
        }
    }

    [Test]
    public async Task An_order_without_lines_is_an_invalid_value()
    {
        // Arrange
        var orders = new FakeOrderRepository();
        var handler = new PlaceOrderCommandHandler(orders);

        // Act
        var placed = await handler.Handle(new PlaceOrderCommand([]), CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Given.ErrorsOf(placed) is [InvalidValueError { Code: "sample.order.no_lines" }]).IsTrue();
            await Assert.That(orders.Saved).IsEmpty();
        }
    }

    [Test]
    public async Task Every_line_below_one_is_reported()
    {
        // Arrange
        var orders = new FakeOrderRepository();
        var handler = new PlaceOrderCommandHandler(orders);
        PlaceOrderLine[] lines = [new("coffee", 0), new("tea", 1), new("cake", -1)];

        // Act
        var placed = await handler.Handle(new PlaceOrderCommand(lines), CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(Given.ErrorsOf(placed).Select(error => (string)error.Parameters["product"]!))
                .IsEquivalentTo(["coffee", "cake"]);
            await Assert.That(Given.ErrorsOf(placed).All(error => error is InvalidValueError { Code: "sample.order.quantity_below_one" }))
                .IsTrue();
            await Assert.That(orders.Saved).IsEmpty();
        }
    }
}
