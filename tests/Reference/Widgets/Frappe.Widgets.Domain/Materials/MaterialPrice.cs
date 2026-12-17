using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Materials;

/// <summary>What a kilo of a material costs today. It belongs to no business, and the application keeps it up to date.</summary>
internal sealed class MaterialPrice : AggregateRoot<MaterialCode>
{
    private MaterialPrice(MaterialCode id, decimal perKilo)
        : base(id) => PerKilo = perKilo;

    public decimal PerKilo { get; private set; }

    public static MaterialPrice Quote(MaterialCode material, decimal perKilo) => new(material, perKilo);
}
