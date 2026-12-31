using Frappe.Branches.Application.Stops;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>Where a food truck of Buenos Aires may stop.</summary>
public sealed class StopPlacesTests
{
    /// <summary>
    /// Its hours are of one clock. Another zone with the same hour is as good; one with another hour would open it when nobody
    /// expects it, and a zone that agrees only a part of the year is asked on the day of the stop.
    /// </summary>
    [Test]
    [Arguments("America/Argentina/Cordoba", "2027-01-12", null)]
    [Arguments("America/New_York", "2027-01-12", StopErrors.OtherClockCode)]
    [Arguments("America/Santiago", "2027-01-12", null)]
    [Arguments("America/Santiago", "2027-07-13", StopErrors.OtherClockCode)]
    public async Task City_HasTheHourOfTheFoodTruck_ThatDay(string zone, string day, string? refusal)
    {
        StopPlaces places = new(new(new CityOf(zone)));
        var branch = Palermo();

        var accepted = await places.AcceptAsync(
            branch,
            Schedule.Of(branch.Id, BuenosAires, Now),
            Once(day, "12:00-15:00"),
            confirmsDistance: false,
            Now,
            CancellationToken.None
        );

        await Assert.That(accepted.IsSuccess ? null : accepted.Error.Code).IsEqualTo(refusal);
    }
}
