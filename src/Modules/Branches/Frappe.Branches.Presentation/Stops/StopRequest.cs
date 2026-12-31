using System.Text.Json.Serialization;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Places;
using Frappe.Branches.Domain.Timetables;
using Frappe.Branches.Presentation.Schedules;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Stops;

/// <summary>Where a food truck goes, and when: once, or every week.</summary>
/// <param name="Hours">Its hours, of the day it starts.</param>
/// <param name="IsPublic">
/// Whether others see its place. It has to be said: a stop may be somebody's home. When they do not, they see its hours and its city.
/// </param>
/// <param name="Place">Where it is.</param>
/// <param name="Date">Its day, for one that goes once. This or <c>repeats</c>, and only one.</param>
/// <param name="Repeats">Its day of every week, for one that goes each.</param>
/// <param name="ConfirmsDistance">Whether it is right that the point is far from the city.</param>
internal sealed record StopRequest(
    ShiftRequest Hours,
    [property: JsonRequired] bool IsPublic,
    StopPlaceRequest Place,
    DateOnly? Date = null,
    RepetitionRequest? Repeats = null,
    bool ConfirmsDistance = false
)
{
    private static Result<(StopPlace Place, LocalityCode Locality)> AddressMissing =>
        Error.Validation(AddressLine.InvalidCode, "A stop has a place.");

    public Result<Stop> Read(StopId id)
    {
        var v = new RequestValidator();
        var shift = v.Field("hours", Shift.Read(Hours?.From, Hours?.To));
        var (place, locality) = v.Field("place", Place is null ? AddressMissing : Place.Read());
        var isOnce = v.Field(
            "date",
            (Date is null) == (Repeats is null) ? StopErrors.When : Result.Of(Date is not null)
        );
        var read = v.Build(() => new StopSpot(locality, place, IsPublic));
        if (read.IsFailure)
            return read.Error;

        if (isOnce)
            return Stop.Once(id, Date!.Value, shift, read.Value);

        var (weekday, from, until) = Repeats!;
        var day = v.Field("repeats", Weekdays.Read(weekday) is { } one ? Result.Of(one) : StopErrors.When);
        var known = v.Build(() => day);
        if (known.IsFailure)
            return known.Error;

        var weekly = v.Field("repeats", Stop.Weekly(id, day, from, until, shift, read.Value));
        return v.Build(() => weekly);
    }

    // It may be somebody's home.
    public override string ToString() => nameof(StopRequest);
}
