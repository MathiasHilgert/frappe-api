using Frappe.Branches.Domain.Places;

namespace Frappe.Branches.Application.Branches;

/// <summary>Where a branch is, for one of its owners.</summary>
/// <param name="Street">The street.</param>
/// <param name="Number">As it is written on the door.</param>
/// <param name="PostalCode">Its postal code, when somebody said it.</param>
/// <param name="Unit">Its unit inside the building.</param>
/// <param name="Floor">Its floor.</param>
/// <param name="InsideOf">What it is inside of, such as a mall.</param>
/// <param name="Point">Where it is on the map, when somebody said it.</param>
/// <param name="FoundBy">How the address was found.</param>
internal sealed record ShownAddress(
    string Street,
    string Number,
    string? PostalCode,
    string? Unit,
    string? Floor,
    string? InsideOf,
    ShownPoint? Point,
    AddressSource FoundBy
)
{
    public static ShownAddress? Of(Address? address)
    {
        if (address is null)
            return null;

        return new(
            address.Street,
            address.Number,
            address.PostalCode,
            address.Unit,
            address.Floor,
            address.InsideOf,
            address.Point is { } point ? new(point.Latitude, point.Longitude) : null,
            address.FoundBy
        );
    }

    // It may be somebody's home.
    public override string ToString() => nameof(ShownAddress);
}
