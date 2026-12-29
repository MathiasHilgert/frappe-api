namespace Frappe.Branches.Application.Branches;

/// <summary>A point of the map.</summary>
/// <param name="Latitude">The latitude, in degrees.</param>
/// <param name="Longitude">The longitude, in degrees.</param>
internal sealed record ShownPoint(double Latitude, double Longitude)
{
    // It may be somebody's home.
    public override string ToString() => nameof(ShownPoint);
}
