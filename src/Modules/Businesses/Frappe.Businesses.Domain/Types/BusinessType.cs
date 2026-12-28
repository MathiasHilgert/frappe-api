using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Types;

/// <summary>
/// What a business can be: a restaurant, a bar, a bakery. Everybody reads the same catalogue, and only its reviewed file
/// changes it.
/// </summary>
internal sealed class BusinessType : Entity<BusinessTypeCode>
{
    private BusinessType(
        BusinessTypeCode id,
        LocalizedText name,
        LocalizedText description,
        int position,
        bool isRetired
    )
        : base(id)
    {
        Name = name;
        Description = description;
        Position = position;
        IsRetired = isRetired;
    }

    public LocalizedText Name { get; private set; }

    /// <summary>What makes somebody choose it.</summary>
    public LocalizedText Description { get; private set; }

    /// <summary>Its place in the file, which is the order people choose from.</summary>
    public int Position { get; private set; }

    /// <summary>No longer offered. It is never deleted: a business that has it still shows its name.</summary>
    public bool IsRetired { get; private set; }

    public static BusinessType List(
        BusinessTypeCode code,
        LocalizedText name,
        LocalizedText description,
        int position
    ) => new(code, name, description, position, isRetired: false);

    public void Describe(LocalizedText name, LocalizedText description, int position)
    {
        Name = name;
        Description = description;
        Position = position;
        IsRetired = false;
    }

    public void Retire() => IsRetired = true;
}
