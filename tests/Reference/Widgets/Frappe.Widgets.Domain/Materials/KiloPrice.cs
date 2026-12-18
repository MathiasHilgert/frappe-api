using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Domain.Materials;

/// <summary>What a kilo costs: never negative.</summary>
internal sealed record KiloPrice : IValueObject<decimal>
{
    public const string NegativeCode = "widgets.kilo_price.negative";

    private KiloPrice(decimal value) => Value = value;

    public decimal Value { get; }

    public static Result<KiloPrice> Create(decimal value) =>
        value >= 0 ? new KiloPrice(value) : Error.Validation(NegativeCode, "A price cannot be negative.");

    public static KiloPrice FromStorage(decimal value) => new(value);
}
