using System.Globalization;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Places;

/// <summary>
/// Where a food truck stops, inside a city. It is kept whole in one encrypted value: a stop may be a private party, at
/// the home of somebody.
/// </summary>
[Personal]
internal sealed record StopPlace : IValueObject<string>
{
    public const int MaxName = 80;
    public const int MaxStreet = 140;

    /// <summary>
    /// What the stored text starts with. Another shape of it takes another number, and this one is still read.
    /// </summary>
    private const string Format = "1";

    private const int Lines = 5;

    private StopPlace(string name, string? street, MapPoint? point)
    {
        Name = name;
        Street = street;
        Point = point;
    }

    /// <summary>What people call it: <c>Plaza Serrano</c>.</summary>
    public string Name { get; }

    /// <summary>Its street and number, in one line, when it has one.</summary>
    public string? Street { get; }

    public MapPoint? Point { get; }

    /// <summary>One line for each piece, in their order: no piece has a line of its own to break it.</summary>
    public string Value =>
        string.Join(
            '\n',
            Format,
            Name,
            Street,
            Point?.Latitude.ToString("R", CultureInfo.InvariantCulture),
            Point?.Longitude.ToString("R", CultureInfo.InvariantCulture)
        );

    /// <summary>Each piece was read by <see cref="AddressLine"/>.</summary>
    public static StopPlace Of(string name, string? street, MapPoint? point) => new(name, street, point);

    public static StopPlace FromStorage(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var lines = value.Split('\n');
        if (lines.Length != Lines || lines[0] is not Format)
            throw new FormatException("It is not a place that this version of the platform writes.");

        var point =
            lines[3].Length == 0
                ? null
                : MapPoint
                    .Create(
                        double.Parse(lines[3], CultureInfo.InvariantCulture),
                        double.Parse(lines[4], CultureInfo.InvariantCulture)
                    )
                    .Value;
        return new(lines[1], lines[2].Length == 0 ? null : lines[2], point);
    }

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => "***";
}
