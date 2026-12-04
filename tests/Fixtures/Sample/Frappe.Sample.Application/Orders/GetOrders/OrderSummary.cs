namespace Frappe.Sample.Application.Orders.GetOrders;

/// <summary>One order of an <see cref="OrderList"/>.</summary>
/// <param name="Id">The order.</param>
/// <param name="Lines">How many lines it has.</param>
/// <param name="IsCancelled">Whether it was cancelled.</param>
internal sealed record OrderSummary(Guid Id, int Lines, bool IsCancelled);
