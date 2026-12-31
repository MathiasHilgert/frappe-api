using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Schedules;

/// <summary>When a branch is open in a normal week, whole, with the names it is read with.</summary>
/// <param name="Week">The hours of the branch.</param>
/// <param name="LastOrderMinutes">How many minutes before it closes it takes the last order.</param>
/// <param name="Services">What each way of serving has of its own.</param>
/// <param name="Moments">
/// Breakfast, lunch and the rest, inside the hours of the branch. What starts before the hour its day of work ends is
/// of its night: 01:00 of a Friday is the one from Friday to Saturday. A period has none: they are cut to its hours.
/// </param>
internal sealed record HoursRequest(
    WeekRequest Week,
    int LastOrderMinutes = 0,
    ServicesHoursRequest? Services = null,
    IReadOnlyList<MomentRequest>? Moments = null
)
{
    public Result<Hours> Read()
    {
        var v = new RequestValidator();
        var week = v.Field("week", Week?.Read() ?? TimetableErrors.DaysMissing);
        var lastOrder = v.Field("lastOrderMinutes", LastOrder.Create(LastOrderMinutes));
        var services = Services is null
            ? new Dictionary<Service, ServiceHours>()
            : v.Field("services", Services.Read());
        // A list that is too long is one mistake, and is not looked into.
        var moments =
            Moments?.Count > Hours.MaxMoments
                ? v.Field("moments", Result.Failure<IReadOnlyList<Moment>>(TimetableErrors.TooManyMoments))
                : v.Values("moments", Moments ?? [], moment => moment?.Read() ?? TimetableErrors.MomentWithNoDays);
        var read = v.Build(() => new Hours(week, lastOrder, services));
        if (read.IsFailure)
            return read;

        var hours = v.Field("moments", Hours.With(read.Value, moments));
        return v.Build(() => hours);
    }
}
