using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Localities;

/// <summary>
/// A city or a town: a place people live in and name in an address. It is not a level of how its country divides
/// itself; it is inside one division, the narrowest that holds it.
/// </summary>
internal sealed class Locality : Entity<LocalityCode>
{
    private Locality(
        LocalityCode id,
        CountryCode country,
        string name,
        string searchName,
        DivisionCode division,
        DivisionCode? government,
        string timeZone,
        LocalityCode? partOf,
        bool isRetired
    )
        : base(id)
    {
        Country = country;
        Name = name;
        SearchName = searchName;
        Division = division;
        Government = government;
        TimeZone = timeZone;
        PartOf = partOf;
        IsRetired = isRetired;
    }

    public CountryCode Country { get; }

    /// <summary>Its official name, in the language of its country.</summary>
    public string Name { get; private set; }

    /// <summary>The name folded by <see cref="SearchText"/>, which is what a search compares.</summary>
    public string SearchName { get; private set; }

    /// <summary>The division it is in: the narrowest one. The divisions above that one hold it too.</summary>
    public DivisionCode Division { get; private set; }

    /// <summary>
    /// The division that governs it locally, when that is not one it is in: in some countries the two hierarchies do
    /// not nest.
    /// </summary>
    public DivisionCode? Government { get; private set; }

    /// <summary>The IANA time zone of the place: its own, or the one of the division it is in.</summary>
    public string TimeZone { get; private set; }

    /// <summary>
    /// The locality it is a piece of, when its source counts it inside another one: a neighbourhood of a city, a
    /// town of a conurbation. A whole is never a piece of another.
    /// </summary>
    public LocalityCode? PartOf { get; private set; }

    /// <summary>No longer exists. It is never deleted: whoever stored its code can still read its name.</summary>
    public bool IsRetired { get; private set; }

    /// <summary>The latitude of its centre, in degrees; none where its source gives no centre.</summary>
    public double? Latitude { get; private set; }

    /// <summary>The longitude of its centre, in degrees.</summary>
    public double? Longitude { get; private set; }

    /// <summary>About the middle of it: whether something else is near it is told from there.</summary>
    public MapPoint? Centre => (Latitude, Longitude) is ({ } latitude, { } longitude) ? new(latitude, longitude) : null;

    public static Locality List(LocalityCode code, CountryCode country, LocalityPlace place) =>
        new(
            code,
            country,
            place.Name,
            SearchText.Fold(place.Name),
            place.Division,
            place.Government,
            place.TimeZone,
            place.PartOf,
            isRetired: false
        )
        {
            Latitude = place.Centre?.Latitude,
            Longitude = place.Centre?.Longitude,
        };

    public void Describe(LocalityPlace place)
    {
        Name = place.Name;
        SearchName = SearchText.Fold(place.Name);
        Division = place.Division;
        Government = place.Government;
        TimeZone = place.TimeZone;
        PartOf = place.PartOf;
        (Latitude, Longitude) = (place.Centre?.Latitude, place.Centre?.Longitude);
        IsRetired = false;
    }

    public void Retire() => IsRetired = true;
}
