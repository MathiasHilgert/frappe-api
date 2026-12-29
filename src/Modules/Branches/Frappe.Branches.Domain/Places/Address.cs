using System.Globalization;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Places;

/// <summary>
/// Where a branch is, inside its city. It is kept whole in one encrypted value: a branch may be the home of whoever cooks in it.
/// </summary>
[Personal]
internal sealed record Address : IValueObject<string>
{
    /// <summary>What the stored text starts with. Another shape of it takes another number, and this one is still read.</summary>
    private const string Format = "1";

    private const int Lines = 10;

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

    public AddressSource FoundBy { get; }

    /// <summary>One line for each piece, in their order: no piece has a line of its own to break it.</summary>
    public string Value =>
        string.Join(
            '\n',
            Format,
            Street,
            Number,
            PostalCode,
            Unit,
            Floor,
            InsideOf,
            Point?.Latitude.ToString("R", CultureInfo.InvariantCulture),
            Point?.Longitude.ToString("R", CultureInfo.InvariantCulture),
            FoundBy is AddressSource.Search ? "search" : "by_hand"
        );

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
        };
    }

    public static Address FromStorage(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var lines = value.Split('\n');
        if (lines.Length != Lines || lines[0] is not Format)
            throw new FormatException("It is not an address that this version of the platform writes.");

        return new(lines[1], lines[2], lines[9] is "search" ? AddressSource.Search : AddressSource.ByHand)
        {
            PostalCode = Read(lines[3]),
            Unit = Read(lines[4]),
            Floor = Read(lines[5]),
            InsideOf = Read(lines[6]),
            Point =
                lines[7].Length == 0
                    ? null
                    : MapPoint
                        .Create(
                            double.Parse(lines[7], CultureInfo.InvariantCulture),
                            double.Parse(lines[8], CultureInfo.InvariantCulture)
                        )
                        .Value,
        };

        static string? Read(string line) => line.Length == 0 ? null : line;
    }

    /// <summary>The same place, with other words on how to find its door.</summary>
    public Address With(Change<string> unit, Change<string> floor, Change<string> insideOf) =>
        this with
        {
            Unit = unit.Over(Unit),
            Floor = floor.Over(Floor),
            InsideOf = insideOf.Over(InsideOf),
        };

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => "***";
}
