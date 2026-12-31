using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Places;

/// <summary>A point of the map, in degrees. The one of a branch may be somebody's home.</summary>
internal sealed record MapPoint
{
    public const string InvalidCode = "branches.point.invalid";

    public const string NeededCode = "branches.point.needed";

    public static readonly Error Needed = Error.Validation(
        NeededCode,
        "An address of the search says its point. One that was written by hand is said to be so."
    );

    private const double KilometresOfTheRadius = 6371.0088;

    private MapPoint(double latitude, double longitude)
    {
        Latitude = latitude;
        Longitude = longitude;
    }

    public double Latitude { get; }

    public double Longitude { get; }

    public static Result<MapPoint> Create(double latitude, double longitude) =>
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180
            ? new MapPoint(latitude, longitude)
            : Error.Validation(InvalidCode, "A point has a latitude from -90 to 90 and a longitude from -180 to 180.");

    /// <summary>How far another point is, in a straight line over the ground.</summary>
    public double KilometresTo(MapPoint other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var (north, east) = (Radians(other.Latitude - Latitude) / 2, Radians(other.Longitude - Longitude) / 2);
        var arc =
            Math.Pow(Math.Sin(north), 2)
            + (Math.Cos(Radians(Latitude)) * Math.Cos(Radians(other.Latitude)) * Math.Pow(Math.Sin(east), 2));
        return 2 * KilometresOfTheRadius * Math.Asin(Math.Sqrt(Math.Min(1, arc)));
    }

    // It is personal: where somebody lives never appears in a log.
    public override string ToString() => "***";

    private static double Radians(double degrees) => degrees * Math.PI / 180;
}
