using Frappe.UseCases;

namespace Frappe.Sample.Application.Orders.CancelOrder;

/// <summary>Cancels the order <paramref name="OrderId"/>.</summary>
/// <param name="OrderId">The order to cancel.</param>
internal sealed record CancelOrderCommand(Guid OrderId) : ICommand;
