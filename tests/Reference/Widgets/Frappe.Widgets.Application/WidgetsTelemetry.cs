using System.Diagnostics.Metrics;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Widgets.Application;

/// <summary>The module's own metrics, and the alerts on them.</summary>
[Alert(
    "FrappeWidgetsCancellationUnconfirmed",
    "A calibration may have happened: nobody confirmed that it was undone.",
    Grows = CancellationUnconfirmedName
)]
[Alert(
    "FrappeWidgetsHeartbeatStopped",
    "The housekeeping clock of widgets stopped ticking.",
    Expression = "(sum(increase(frappe_widgets_heartbeats_total[15m])) or vector(0)) == 0",
    For = "5m"
)]
internal static class WidgetsTelemetry
{
    public const string MeterName = "Frappe.Widgets";

    private const string CancellationUnconfirmedName = "frappe.widgets.calibration.cancellation_unconfirmed";

    private static readonly Meter Meter = new(MeterName);

    public static readonly Counter<long> Heartbeats = Meter.CreateCounter<long>(
        "frappe.widgets.heartbeats",
        description: "Ticks of the module's housekeeping clock."
    );

    public static readonly Counter<long> CancellationUnconfirmed = Meter.CreateCounter<long>(
        CancellationUnconfirmedName,
        description: "Calibrations whose cancellation was never confirmed. They wait for a person."
    );
}
