using Frappe.Platform.Scheduling;

namespace Frappe.Branches.IntegrationTests.Holidays;

/// <summary>
/// A platform of its own where the calendars of Geo are loaded, as the law says them, but for the holidays of the next
/// days: a branch that is put in service is asked for these at once, and a test would find another one each week of the
/// year.
/// </summary>
public class HolidaysApp : BranchesApp
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        var loaded = await Launcher.RunAsync(
            "geo.refresh_holidays",
            TimeProvider.System.GetUtcNow(),
            CancellationToken.None
        );
        if (loaded is not JobOutcome.Completed)
            throw new InvalidOperationException("The calendars were not loaded.");

        await ExecuteAsOwnerAsync("DELETE FROM geo.holidays WHERE date BETWEEN current_date - 2 AND current_date + 17");
    }
}
