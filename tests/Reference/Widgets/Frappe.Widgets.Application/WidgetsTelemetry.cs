using System.Diagnostics.Metrics;

namespace Frappe.Widgets.Application;

internal static class WidgetsTelemetry
{
    public const string MeterName = "Frappe.Widgets";

    private static readonly Meter Meter = new(MeterName);

    public static readonly Counter<long> Heartbeats = Meter.CreateCounter<long>(
        "frappe.widgets.heartbeats",
        description: "Ticks of the module's housekeeping clock. Alert when it stops growing."
    );

    /// <summary>Alert on any: a calibration may have happened and nobody confirmed that it was undone.</summary>
    public static readonly Counter<long> CancellationUnconfirmed = Meter.CreateCounter<long>(
        "frappe.widgets.calibration.cancellation_unconfirmed",
        description: "Calibrations whose cancellation was never confirmed. They wait for a person."
    );
}
