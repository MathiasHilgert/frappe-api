using Frappe.Branches.Application.Holidays.AskHolidays;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.IntegrationTests.Holidays;

/// <summary>
/// The calendar of a year that nobody loaded. It has a platform of its own, since every other test reads that calendar.
/// </summary>
[ClassDataSource<EndOfYearApp>(Shared = SharedType.PerClass)]
public sealed class UnknownCalendarTests(EndOfYearApp app)
{
    private static readonly int Year = TimeProvider.System.GetUtcNow().Year + 1;
    private static readonly DateOnly LabourDay = new(Year, 5, 1);

    /// <summary>It is told as unknown, and not as a place with no holidays: nobody says that one moved.</summary>
    [Test]
    public async Task YearWithNoCalendar_IsTold_AndMovesNothing()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = await client.WorkingAsync();
        using var answered = await client.LoadAsync(
            "branch-holiday-answers",
            new
            {
                calendar = "AR",
                key = "labour-day",
                date = LabourDay,
                branchIds = new[] { branch.Id() },
                answer = "closed",
            }
        );
        answered.EnsureSuccessStatusCode();
        await app.ExecuteAsOwnerAsync("UPDATE geo.holiday_calendars SET year = year + 1000 WHERE place = 'AR'");

        var listed = await client.JsonAsync("branch-holidays");
        var asked = await app.SystemFor(business)
            .SendAsync<AskHolidays, Result>(new(new DateTimeOffset(LabourDay.AddDays(-20), new(15, 0), TimeSpan.Zero)));
        var read = await client.JsonAsync($"branches/{branch.Id()}");

        await Assert.That(asked.Value!.IsSuccess).IsTrue();
        await Assert
            .That(listed.GetProperty("missingCalendars").EnumerateArray().Select(one => one.GetString()))
            .Contains($"AR/{Year}");
        await Assert
            .That(read.GetProperty("schedule").GetProperty("specialDates")[0].GetProperty("needsReview").GetBoolean())
            .IsFalse();
    }
}
