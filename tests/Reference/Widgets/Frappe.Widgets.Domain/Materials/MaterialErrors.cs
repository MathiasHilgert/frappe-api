using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Domain.Materials;

internal static class MaterialErrors
{
    public const string PriceNotFoundCode = "widgets.material.price_not_found";

    public static Error PriceNotFound(MaterialCode material) =>
        Error.NotFound(PriceNotFoundCode, $"The material '{material.Value}' has no price.");
}
