namespace Frappe.Geo.Contracts;

/// <summary>A point of the map.</summary>
/// <param name="Latitude">The latitude, in degrees.</param>
/// <param name="Longitude">The longitude, in degrees.</param>
public sealed record GeoPoint(double Latitude, double Longitude);
