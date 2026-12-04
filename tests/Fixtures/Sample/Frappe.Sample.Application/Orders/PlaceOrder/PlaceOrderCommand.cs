using Frappe.UseCases;

namespace Frappe.Sample.Application.Orders.PlaceOrder;

/// <summary>Places an order; answers its id.</summary>
/// <param name="Lines">The lines ordered.</param>
internal sealed record PlaceOrderCommand(IReadOnlyList<PlaceOrderLine> Lines) : ICommand<Guid>;
