using Frappe.Results;

namespace Frappe.Sample.Domain.Orders;

/// <summary>An order of the sample module: placed with at least one line, cancelled at most once.</summary>
internal sealed class Order
{
    private Order(Guid id, IReadOnlyList<OrderLine> lines)
    {
        Id = id;
        Lines = lines;
    }

    public Guid Id { get; }

    public IReadOnlyList<OrderLine> Lines { get; }

    public bool IsCancelled { get; private set; }

    /// <summary>Places an order, or reports every line that cannot be ordered (DOM-09).</summary>
    public static Result<Order> Place(Guid id, IReadOnlyList<OrderLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count == 0)
        {
            return new InvalidValueError("sample.order.no_lines");
        }

        Error[] errors =
        [
            .. lines.Where(line => line.Quantity < 1)
                .Select(line => new InvalidValueError("sample.order.quantity_below_one", ("product", line.Product), ("quantity", line.Quantity))),
        ];
        return errors.Length == 0 ? new Order(id, [.. lines]) : new Failure(errors);
    }

    /// <summary>Cancels the order; an order is cancelled only once.</summary>
    public Result Cancel()
    {
        if (IsCancelled)
        {
            return new RuleViolationError("sample.order.already_cancelled", ("orderId", Id));
        }

        IsCancelled = true;
        return Result.Success();
    }
}
