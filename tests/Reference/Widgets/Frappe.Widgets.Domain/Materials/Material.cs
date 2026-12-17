using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Materials;

/// <summary>What a widget can be made of. Every business reads the same catalogue and none of them changes it.</summary>
internal sealed class Material : Entity<MaterialCode>
{
    private Material(MaterialCode id, LocalizedText name, bool isRetired)
        : base(id)
    {
        Name = name;
        IsRetired = isRetired;
    }

    public LocalizedText Name { get; private set; }

    /// <summary>No longer offered. It is never deleted: whoever stored its code can still read its name.</summary>
    public bool IsRetired { get; private set; }

    public static Material List(MaterialCode code, LocalizedText name) => new(code, name, isRetired: false);

    public void Describe(LocalizedText name)
    {
        Name = name;
        IsRetired = false;
    }

    public void Retire() => IsRetired = true;
}
