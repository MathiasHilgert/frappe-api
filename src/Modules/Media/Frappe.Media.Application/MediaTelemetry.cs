using System.Diagnostics.Metrics;
using Frappe.Media.Application.Pictures;
using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Media.Application;

/// <summary>The module's own metrics, and the alerts on them. No label holds a picture or a business.</summary>
[Alert(
    "FrappeMediaPicturesFailing",
    "Pictures could not be prepared in twenty minutes, and whoever uploaded them was told. Look at the Worker of pictures.",
    Expression = Failing
)]
internal static class MediaTelemetry
{
    public const string MeterName = "Frappe.Media";

    private const string Failed = "frappe_media_pictures_total{frappe_media_outcome=\"failed\"}";

    /// <summary>
    /// What it grew since its last value before the window, and all of it when it had none: the first one of a host is a
    /// counter that appears already at 1, and one that nobody read for a while is not new.
    /// </summary>
    private const string Failing =
        $"sum((last_over_time({Failed}[30m]) and (resets({Failed}[7d]) > resets({Failed}[10050m] offset 30m))) or "
        + $"(last_over_time({Failed}[30m]) - last_over_time({Failed}[7d] offset 30m) >= 0) or last_over_time({Failed}[30m])) > 0";

    private const string UsedAs = "frappe.media.use";
    private const string Outcome = "frappe.media.outcome";
    private const string WasReady = "ready";

    private static readonly Meter Meter = new(MeterName);

    private static readonly Counter<long> Pictures = Meter.CreateCounter<long>(
        "frappe.media.pictures",
        description: "Pictures a module used, by what for and by how it ended: ready, or why it was refused."
    );

    private static readonly Histogram<double> Waited = Meter.CreateHistogram(
        "frappe.media.picture.wait",
        unit: "s",
        description: "Time from a module using a picture to everybody seeing it.",
        advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = [1, 2, 3, 5, 10, 30, 60, 300, 1200] }
    );

    private static readonly Histogram<double> Duration = Meter.CreateHistogram(
        "frappe.media.call",
        unit: "s",
        description: "Time of a call to the Worker of pictures, by how it ended.",
        advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = [0.25, 0.5, 1, 2, 3, 5, 10, 30] }
    );

    public static void Ready(PictureUse use, TimeSpan waited)
    {
        Pictures.Add(1, new(UsedAs, use.Kind), new(Outcome, WasReady));
        Waited.Record(waited.TotalSeconds, new KeyValuePair<string, object?>(UsedAs, use.Kind));
    }

    public static void Refused(PictureUse use, RefusalReason reason) =>
        Pictures.Add(1, new(UsedAs, use.Kind), new(Outcome, reason.Told()));

    public static void Asked(Preparation? prepared, TimeSpan duration) =>
        Duration.Record(
            duration.TotalSeconds,
            new KeyValuePair<string, object?>(
                Outcome,
                prepared is null ? "no_answer" : prepared.Refused?.Told() ?? WasReady
            )
        );
}
