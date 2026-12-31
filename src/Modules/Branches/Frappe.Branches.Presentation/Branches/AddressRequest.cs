using System.Text.Json.Serialization;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Branches;

/// <summary>Where a branch is.</summary>
/// <param name="Locality">Its city or its town, by its code: one of its country.</param>
/// <param name="Street">The street.</param>
/// <param name="Number">As it is written on the door, which may be <c>s/n</c>.</param>
/// <param name="FoundBy">Whether it was chosen from the search, which always says its point, or written.</param>
/// <param name="PostalCode">Its postal code.</param>
/// <param name="Unit">Its unit inside the building.</param>
/// <param name="Floor">Its floor.</param>
/// <param name="InsideOf">What it is inside of, such as a mall or a market.</param>
/// <param name="Point">Where it is on the map. The owner may always put it, however the address was found.</param>
/// <param name="ConfirmsDistance">Whether it is right that the point is far from the city.</param>
internal sealed record AddressRequest(
    [property: MapsTo<LocalityCode>] string Locality,
    string Street,
    string Number,
    [property: JsonRequired] AddressSource FoundBy,
    string? PostalCode = null,
    string? Unit = null,
    string? Floor = null,
    string? InsideOf = null,
    PointRequest? Point = null,
    bool ConfirmsDistance = false
)
{
    public Result<ReadAddress> Read()
    {
        var v = new RequestValidator();
        var locality = v.Field("locality", LocalityCode.Create(Locality));
        AddressDraft draft = new(
            v.Field("street", AddressLine.Create(Street, AddressLine.MaxStreet)),
            v.Field("number", AddressLine.Create(Number, AddressLine.MaxNumber)),
            Piece("postalCode", PostalCode, AddressLine.MaxPostalCode),
            Piece("unit", Unit, AddressLine.MaxUnit),
            Piece("floor", Floor, AddressLine.MaxFloor),
            Piece("insideOf", InsideOf, AddressLine.MaxInsideOf),
            ReadPoint(),
            v.Field("foundBy", Enum.IsDefined(FoundBy) ? Result.Of(FoundBy) : BranchErrors.AddressSourceUnknown)
        );
        return v.Build(() => new ReadAddress(Address.Of(draft), locality, ConfirmsDistance));

        string? Piece(string field, string? written, int max) =>
            written is null ? null : v.Field(field, AddressLine.Create(written, max));

        MapPoint? ReadPoint()
        {
            if (Point is not null)
                return v.Field("point", MapPoint.Create(Point.Latitude, Point.Longitude));

            return FoundBy is AddressSource.Search ? v.Field("point", Result.Failure<MapPoint>(MapPoint.Needed)) : null;
        }
    }

    // It may be somebody's home.
    public override string ToString() => nameof(AddressRequest);
}
