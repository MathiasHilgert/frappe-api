using System.Diagnostics.Metrics;

namespace Frappe.Branches.Application;

/// <summary>The metrics of the module that no event counts. No label holds a business nor a branch.</summary>
internal static class BranchesTelemetry
{
    public const string MeterName = "Frappe.Branches";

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
