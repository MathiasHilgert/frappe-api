using System.Globalization;

namespace Frappe.Geo.Domain.Localities;

/// <summary>A point of the map, in degrees.</summary>
internal sealed record MapPoint(double Latitude, double Longitude)
{
    /// <summary>Reads one as a file writes it, <c>-34.60841,-58.37214</c>.</summary>
    public static bool TryRead(string? text, out MapPoint? point)
    {
        point =
            text?.Split(',') is [var latitude, var longitude]
            && Degrees(latitude) is >= -90 and <= 90 and var north
            && Degrees(longitude) is >= -180 and <= 180 and var east
                ? new(north, east)
                : null;
        return point is not null;
    }

    private static double? Degrees(string text) =>
        double.TryParse(
            text,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out var degrees
        )
            ? degrees
            : null;
}
