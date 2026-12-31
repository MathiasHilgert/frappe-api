using System.Diagnostics.Metrics;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Branches.Application;

/// <summary>
/// The metrics of the module that no event counts, and the alerts. No label holds a business nor a branch.
/// </summary>
// A job is late when it did not end well in the time between two of its runs and one hour more, which is also what a
// new installation has for its first one. Each start of a host is another counter, so what one had when it appeared
// counts too. What fails later, in one business, is a dead letter of the platform.
[Alert(
    "FrappeBranchesJobsStopped",
    "{{ $labels.frappe_job_name }} has not ended well for hours: branches stay open after their last day, or nobody is asked about a holiday.",
    Expression = $"""
        (label_replace({JobsRanTwoHoursAgo}, "frappe_job_name", "{Settles}", "", "")
            unless on(frappe_job_name) {SettledInTime} > 0)
          or (label_replace({InstalledADayAgo}, "frappe_job_name", "{Asks}", "", "")
            unless on(frappe_job_name) {AskedInTime} > 0)
        """,
    For = "1h"
)]
// With few of them, a chain that closes some branches is many times the usual: under the floor nobody has to look.
[Alert(
    "FrappeBranchesOddClosures",
    "{{ $value | humanize }} branches were closed for good in an hour, far above the usual of the week: an account may be stolen.",
    Expression = $"{ClosedInAnHour} > 20 and {ClosedInAnHour} > 5 * {ClosedInAWeek} / 168"
)]
internal static class BranchesTelemetry
{
    public const string MeterName = "Frappe.Branches";

    private const string Settles = "branches.settle_branches";
    private const string Asks = "branches.ask_holidays";
    private const string Ended = "frappe_platform_job_ticks_total";
    private const string Closed = "frappe_branches_branch_closed_total";
    private const string Settled = $$"""{{Ended}}{frappe_job_name="{{Settles}}",frappe_job_outcome="Completed"}""";
    private const string Asked = $$"""{{Ended}}{frappe_job_name="{{Asks}}",frappe_job_outcome="Completed"}""";

    /// <summary>
    /// Some job of the platform had run by then: whoever runs them was there. The one of every hour is due within the
    /// hour that the alert waits.
    /// </summary>
    private const string JobsRanTwoHoursAgo = $"max(last_over_time({Ended}[7d] offset 2h))";

    /// <summary>
    /// Some job of the module had. The one of every day is not due yet where the module has just arrived.
    /// </summary>
    private const string InstalledADayAgo =
        $$"""max(last_over_time({{Ended}}{frappe_job_name=~"{{Settles}}|{{Asks}}"}[7d] offset 25h))""";

    // What a counter grew since its last value before the window, and all of it when it had none. The function
    // `increase` sees nothing of what happened while nobody read it.
    private const string SettledInTime =
        $"sum by (frappe_job_name) ((last_over_time({Settled}[2h]) and (resets({Settled}[7d]) > resets({Settled}[9960m] offset 2h))) or "
        + $"(last_over_time({Settled}[2h]) - last_over_time({Settled}[7d] offset 2h) >= 0) or last_over_time({Settled}[2h]))";

    private const string AskedInTime =
        $"sum by (frappe_job_name) ((last_over_time({Asked}[25h]) and (resets({Asked}[7d]) > resets({Asked}[8580m] offset 25h))) or "
        + $"(last_over_time({Asked}[25h]) - last_over_time({Asked}[7d] offset 25h) >= 0) or last_over_time({Asked}[25h]))";

    private const string ClosedInAnHour =
        $"sum((last_over_time({Closed}[1h]) and (resets({Closed}[7d]) > resets({Closed}[10020m] offset 1h))) or "
        + $"(last_over_time({Closed}[1h]) - last_over_time({Closed}[7d] offset 1h) >= 0) or last_over_time({Closed}[1h]))";

    private const string ClosedInAWeek =
        $"sum((last_over_time({Closed}[7d]) unless last_over_time({Closed}[7d] offset 7d)) or increase({Closed}[7d]))";

    private static readonly Meter Meter = new(MeterName);

    private static readonly Histogram<double> Preparation = Meter.CreateHistogram(
        "frappe.branches.branch.preparation",
        unit: "s",
        description: "Time from a branch being created to being put in service for the first time.",
        advice: new InstrumentAdvice<double>
        {
            HistogramBucketBoundaries = [300, 1800, 7200, 28_800, 86_400, 259_200, 604_800, 1_209_600, 2_592_000],
        }
    );

    public static void Prepared(TimeSpan duration) => Preparation.Record(duration.TotalSeconds);
}
