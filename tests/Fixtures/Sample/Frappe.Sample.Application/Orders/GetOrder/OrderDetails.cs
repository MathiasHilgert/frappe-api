namespace Frappe.Sample.Application.Orders.GetOrder;

/// <summary>One order, as <see cref="GetOrderQuery"/> answers it.</summary>
/// <param name="Id">The order.</param>
/// <param name="Lines">How many lines it has.</param>
/// <param name="IsCancelled">Whether it was cancelled.</param>
internal sealed record OrderDetails(Guid Id, int Lines, bool IsCancelled);
