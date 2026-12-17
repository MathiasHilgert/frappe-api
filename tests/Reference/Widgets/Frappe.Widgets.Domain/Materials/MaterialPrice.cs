using Frappe.Platform.Domain;
using Frappe.Widgets.Domain.Materials.Events;

namespace Frappe.Widgets.Domain.Materials;

/// <summary>What a kilo of a material costs today. It belongs to no business, and the application keeps it up to date.</summary>
internal sealed class MaterialPrice : AggregateRoot<MaterialCode>
{
    private MaterialPrice(MaterialCode id, decimal perKilo)
        : base(id) => PerKilo = perKilo;

    public decimal PerKilo { get; private set; }

    /// <summary>The price every business was last told; none until the first change is announced.</summary>
    public decimal? AnnouncedPerKilo { get; private set; }

    public static MaterialPrice Quote(MaterialCode material, decimal perKilo) => new(material, perKilo);

    /// <summary>Changes the price. The same price again is not a change, and tells nobody.</summary>
    public void Reprice(decimal perKilo)
    {
        if (perKilo == PerKilo)
            return;

        PerKilo = perKilo;
        Raise(new MaterialRepriced(Id, perKilo));
    }

    public void Announce(decimal perKilo) => AnnouncedPerKilo = perKilo;
}
