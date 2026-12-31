using Frappe.Branches.Domain.Places;
using Frappe.Branches.Presentation.Branches;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Stops;

/// <summary>Where a food truck stops.</summary>
/// <param name="Name">What people call it, such as a square.</param>
/// <param name="Locality">Its city or its town, by its code: one of its country, with the same hour.</param>
/// <param name="Street">Its street and number, when it has one.</param>
/// <param name="Point">Where it is on the map.</param>
internal sealed record StopPlaceRequest(
    string Name,
    [property: MapsTo<LocalityCode>] string Locality,
    string? Street = null,
    PointRequest? Point = null
)
{
    public Result<(StopPlace Place, LocalityCode Locality)> Read()
    {
        var v = new RequestValidator();
        var name = v.Field("name", AddressLine.Create(Name, StopPlace.MaxName));
        var locality = v.Field("locality", LocalityCode.Create(Locality));
        var street = Street is null ? null : v.Field("street", AddressLine.Create(Street, StopPlace.MaxStreet));
        var point = Point is null ? null : v.Field("point", MapPoint.Create(Point.Latitude, Point.Longitude));
        return v.Build(() => (StopPlace.Of(name, street, point), locality));
    }

    // It may be somebody's home.
    public override string ToString() => nameof(StopPlaceRequest);
}
