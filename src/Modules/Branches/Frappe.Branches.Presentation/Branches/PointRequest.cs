using System.Text.Json.Serialization;

namespace Frappe.Branches.Presentation.Branches;

/// <summary>A point of the map.</summary>
/// <param name="Latitude">The latitude, in degrees.</param>
/// <param name="Longitude">The longitude, in degrees.</param>
internal sealed record PointRequest([property: JsonRequired] double Latitude, [property: JsonRequired] double Longitude)
{
    // It may be somebody's home.
    public override string ToString() => nameof(PointRequest);
}
