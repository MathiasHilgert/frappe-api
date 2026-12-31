using System.Globalization;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Places;

/// <summary>
/// Where a branch is, inside its city. It is kept whole in one encrypted value: a branch may be the home of whoever
/// cooks in it.
/// </summary>
[Personal]
internal sealed record Address : IValueObject<string>
{
    /// <summary>
    /// In kilometres. How far its point may be corrected from where it was put: what is further is another place.
    /// </summary>
    public const double FurthestCorrection = 0.3;

    /// <summary>
    /// What the stored text starts with. Another shape of it takes another number, and the ones before are still read.
    /// </summary>
    private const string Format = "1";

    private const int Lines = 10;

    /// <summary>The one whose point was corrected ends with where it had been put.</summary>
    private const string CorrectedFormat = "2";

    private const int CorrectedLines = 12;

    private Address(string street, string number, AddressSource foundBy)
    {
        Street = street;
        Number = number;
        FoundBy = foundBy;
    }

    public string Street { get; }

    /// <summary>As it is written on the door, which may be <c>s/n</c>.</summary>
    public string Number { get; }

    public string? PostalCode { get; private init; }

    public string? Unit { get; private init; }

    public string? Floor { get; private init; }

    /// <summary>What it is inside of, such as a mall or a market.</summary>
    public string? InsideOf { get; private init; }

    public MapPoint? Point { get; private init; }

    /// <summary>
    /// Where its point was put when somebody said the address. Every correction is measured from there, so many small
    /// ones never add up to a move that nobody was told of.
    /// </summary>
    public MapPoint? PutAt { get; private init; }

    public AddressSource FoundBy { get; }

    /// <summary>One line for each piece, in their order: no piece has a line of its own to break it.</summary>
    public string Value =>
        PutAt == Point
            ? Text(Format)
            : string.Join('\n', Text(CorrectedFormat), Text(PutAt?.Latitude), Text(PutAt?.Longitude));

    public static Address Of(AddressDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return new(draft.Street, draft.Number, draft.FoundBy)
        {
            PostalCode = draft.PostalCode,
            Unit = draft.Unit,
            Floor = draft.Floor,
            InsideOf = draft.InsideOf,
            Point = draft.Point,
            PutAt = draft.Point,
        };
    }

    public static Address FromStorage(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var lines = value.Split('\n');
        var isCorrected = lines[0] is CorrectedFormat && lines.Length is CorrectedLines;
        if (!isCorrected && (lines.Length != Lines || lines[0] is not Format))
            throw new FormatException("It is not an address that this version of the platform writes.");

        return new(lines[1], lines[2], lines[9] is "search" ? AddressSource.Search : AddressSource.ByHand)
        {
            PostalCode = Read(lines[3]),
            Unit = Read(lines[4]),
            Floor = Read(lines[5]),
            InsideOf = Read(lines[6]),
            Point = PointOf(lines[7], lines[8]),
            PutAt = isCorrected ? PointOf(lines[10], lines[11]) : PointOf(lines[7], lines[8]),
        };

        static string? Read(string line) => line.Length == 0 ? null : line;

        static MapPoint? PointOf(string latitude, string longitude) =>
            latitude.Length == 0
                ? null
                : MapPoint
                    .Create(
                        double.Parse(latitude, CultureInfo.InvariantCulture),
                        double.Parse(longitude, CultureInfo.InvariantCulture)
                    )
                    .Value;
    }

    /// <summary>The same place, with other words on how to find its door.</summary>
    public Address With(Change<string> unit, Change<string> floor, Change<string> insideOf) =>
        this with
        {
            Unit = unit.Over(Unit),
            Floor = floor.Over(Floor),
            InsideOf = insideOf.Over(InsideOf),
        };

    /// <summary>
    /// The same place, with its point where the door is. One that has none, or that would go further than a correction,
    /// is said again whole: it is another place for whoever goes there.
    /// </summary>
    public Result<Address> Correcting(MapPoint point)
    {
        ArgumentNullException.ThrowIfNull(point);
        return PutAt?.KilometresTo(point) <= FurthestCorrection
            ? this with
            {
                Point = point,
            }
            : BranchErrors.PointIsAnotherPlace;
    }

    /// <summary>
    /// This one when somebody says again the same address, or the same one with its point corrected. None when it is
    /// another place.
    /// </summary>
    public Address? Keeping(Address said)
    {
        ArgumentNullException.ThrowIfNull(said);
        if (this with { PutAt = said.PutAt, Point = said.Point } != said)
            return null;

        if (Point == said.Point)
            return this;

        return said.Point is { } point && Correcting(point) is { IsSuccess: true, Value: var corrected }
            ? corrected
            : null;
    }

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => "***";

    private static string? Text(double? degrees) => degrees?.ToString("R", CultureInfo.InvariantCulture);

    private string Text(string format) =>
        string.Join(
            '\n',
            format,
            Street,
            Number,
            PostalCode,
            Unit,
            Floor,
            InsideOf,
            Text(Point?.Latitude),
            Text(Point?.Longitude),
            FoundBy is AddressSource.Search ? "search" : "by_hand"
        );
}
