using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Domain.Widgets;

internal sealed record Quantity : IValueObject<int>
{
    public const int Min = 1;
    public const int Max = 100;
    public const string OutOfRangeCode = "widgets.quantity.out_of_range";

    private Quantity(int value) => Value = value;

    public int Value { get; }

    public static Result<Quantity> Create(int value) =>
        value is >= Min and <= Max
            ? new Quantity(value)
            : Error.Validation(OutOfRangeCode, $"Quantity must be between {Min} and {Max}.");

    public static Quantity FromStorage(int value) => new(value);
}
