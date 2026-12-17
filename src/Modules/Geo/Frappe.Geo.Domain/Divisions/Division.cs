using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Divisions;

/// <summary>
/// A part of how a country divides itself, at one of the levels the country names: a province, a department. It
/// hangs from another division or from the country itself. A city is not one: see <c>Locality</c>.
/// </summary>
internal sealed class Division : Entity<DivisionCode>
{
    private Division(
        DivisionCode id,
        CountryCode country,
        string kind,
        string name,
        string searchName,
        DivisionCode? parent,
        string timeZone,
        bool isRetired
    )
        : base(id)
    {
        Country = country;
        Kind = kind;
        Name = name;
        SearchName = searchName;
        Parent = parent;
        TimeZone = timeZone;
        IsRetired = isRetired;
    }

    public CountryCode Country { get; }

    /// <summary>The level it is, one of those its country names.</summary>
    public string Kind { get; private set; }

    /// <summary>Its official name, in the language of its country.</summary>
    public string Name { get; private set; }

    /// <summary>The name folded by <see cref="SearchText"/>, which is what a search compares.</summary>
    public string SearchName { get; private set; }

    public DivisionCode? Parent { get; private set; }

    /// <summary>The IANA time zone of the division: its own, or the one of the nearest level above that names one.</summary>
    public string TimeZone { get; private set; }

    /// <summary>No longer exists. It is never deleted: whoever stored its code can still read its name.</summary>
    public bool IsRetired { get; private set; }

    public static Division List(DivisionCode code, CountryCode country, DivisionPlace place) =>
        new(
            code,
            country,
            place.Kind,
            place.Name,
            SearchText.Fold(place.Name),
            place.Parent,
            place.TimeZone,
            isRetired: false
        );

    public void Describe(DivisionPlace place)
    {
        Kind = place.Kind;
        Name = place.Name;
        SearchName = SearchText.Fold(place.Name);
        Parent = place.Parent;
        TimeZone = place.TimeZone;
        IsRetired = false;
    }

    public void Retire() => IsRetired = true;
}
