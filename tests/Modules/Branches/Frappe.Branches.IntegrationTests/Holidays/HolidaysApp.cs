using Frappe.Platform.Scheduling;

namespace Frappe.Branches.IntegrationTests.Holidays;

/// <summary>
/// A platform of its own where the calendars of Geo are loaded, as the law says them, but for the holidays of the next
/// days: a branch that is put in service is asked for these at once, and a test would find another one each week of the
/// year.
/// </summary>
public class HolidaysApp : BranchesApp
{
    /// <summary>What time it is there.</summary>
    protected virtual TimeProvider Clock => TimeProvider.System;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        var now = Clock.GetUtcNow();
        var loaded = await Launcher.RunAsync("geo.refresh_holidays", now, CancellationToken.None);
        if (loaded is not JobOutcome.Completed)
            throw new InvalidOperationException("The calendars were not loaded.");

        var today = $"date '{now:yyyy-MM-dd}'";
        await ExecuteAsOwnerAsync($"DELETE FROM geo.holidays WHERE date BETWEEN {today} - 2 AND {today} + 17");
    }
}
