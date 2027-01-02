using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Branches.IntegrationTests.Branches;

/// <summary>
/// A branch whose last day ends is closed in every reading at the same instant, before anybody writes it down. In New York the
/// clocks of 2027 go from 02:00 to 03:00 on 14 March (07:00 UTC), and from 02:00 to 01:00 on 7 November (06:00 UTC).
/// </summary>
[NotInParallel(nameof(SettleBranchesTests))]
[ClassDataSource<BranchesApp>(Shared = SharedType.PerTestSession)]
public sealed class EndOfTheLastDayTests(BranchesApp app)
{
    [Test]
    [Arguments("America/Argentina/Buenos_Aires", "2027-05-10", "05:00", "2027-05-11T08:00:00Z")]
    [Arguments("America/New_York", "2027-03-13", "02:30", "2027-03-14T07:00:00Z")]
    [Arguments("America/New_York", "2027-11-06", "01:30", "2027-11-07T05:30:00Z")]
    public async Task EveryReading_SaysTheSame_AroundTheEnd(string zone, string lastDay, string endsAt, string end)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var branch = (await client.WorkingAsync()).Id();
        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE branches.branches SET last_day = '{lastDay}', closing_reason = 'sold' WHERE id = '{branch}';
            UPDATE branches.day_rules SET time_zone = '{zone}', ends_at = '{endsAt}' WHERE schedule_id = '{branch}';
            """
        );
        var ends = DateTimeOffset.Parse(end, null);

        foreach (var minutes in new[] { -1, 0, 1, 20, 45, 90 })
        {
            var expected = minutes < 0 ? "InService open served" : "ClosedForGood closed";

            var read = await ReadAsync(business, new(branch), ends.AddMinutes(minutes));

            await Assert.That((minutes, read)).IsEqualTo((minutes, expected));
        }
    }

    /// <summary>What the branch says of itself, in which of the two lists it is, and whether other modules are told of it.</summary>
    private Task<string> ReadAsync(TenantId business, BranchId branch, DateTimeOffset now) =>
        app.InWorkOfAsync(business, async (services, token) =>
        {
            var branches = services.GetRequiredService<IBranchReader>();
            var stored = (await branches.FindAsync(branch, token))!;
            var day = stored.Schedule.AsTimetable(stored.HasStops).DayOf(now);
            var open = await branches.ListAsync(areClosedForGood: false, now, after: null, 10, token);
            var closed = await branches.ListAsync(areClosedForGood: true, now, after: null, 10, token);
            var served = await branches.ListInServiceAsync(now, after: null, 10, token);

            List<string> said = [stored.Branch.Life.StateOn(day).ToString()];
            said.AddRange(open.Select(_ => "open"));
            said.AddRange(closed.Select(_ => "closed"));
            said.AddRange(served.Select(_ => "served"));
            return string.Join(' ', said);
        });
}
