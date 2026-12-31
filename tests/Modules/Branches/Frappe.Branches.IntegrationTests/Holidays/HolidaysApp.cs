using Frappe.Platform.Scheduling;

namespace Frappe.Branches.IntegrationTests.Holidays;

/// <summary>A platform of its own where the calendars of Geo are loaded, as the law says them.</summary>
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
    }
}
