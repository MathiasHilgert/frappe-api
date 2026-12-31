namespace Frappe.Geo.Application.Localities.GetLocality;

/// <summary>A point of the map.</summary>
/// <param name="Latitude">The latitude, in degrees.</param>
/// <param name="Longitude">The longitude, in degrees.</param>
internal sealed record LocalityCentre(double Latitude, double Longitude);
