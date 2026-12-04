using Frappe.Results;
using Frappe.Sample.Application.Orders.CancelOrder;
using Frappe.Sample.UnitTests.Fakes;

namespace Frappe.Sample.UnitTests.Application;

/// <summary>S8: cancelling an order saves it cancelled; an unknown order is not found; a cancelled order is not cancelled again.</summary>
public sealed class CancelOrderCommandHandlerTests
{
    [Test]
    public async Task Cancelling_an_order_saves_it_cancelled()
    {
        // Arrange
        var orders = new FakeOrderRepository().With(Given.PlacedOrder());
        var handler = new CancelOrderCommandHandler(orders);

        // Act
        var cancelled = await handler.Handle(new CancelOrderCommand(Given.OrderId), CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cancelled is Failure).IsFalse();
            await Assert.That(orders.Saved.Single().IsCancelled).IsTrue();
        }
    }

    [Test]
    public async Task Cancelling_an_unknown_order_is_not_found()
    {
        // Arrange
        var orders = new FakeOrderRepository();
        var handler = new CancelOrderCommandHandler(orders);

        // Act
        var cancelled = await handler.Handle(new CancelOrderCommand(Given.OrderId), CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cancelled is Failure { Errors: [NotFoundError { Code: "sample.order.not_found" }] }).IsTrue();
            await Assert.That(orders.Saved).IsEmpty();
        }
    }

    [Test]
    public async Task Cancelling_a_cancelled_order_violates_a_rule()
    {
        // Arrange
        var orders = new FakeOrderRepository().With(Given.CancelledOrder());
        var handler = new CancelOrderCommandHandler(orders);

        // Act
        var cancelled = await handler.Handle(new CancelOrderCommand(Given.OrderId), CancellationToken.None);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cancelled is Failure { Errors: [RuleViolationError { Code: "sample.order.already_cancelled" }] }).IsTrue();
            await Assert.That(orders.Saved).IsEmpty();
        }
    }
}
