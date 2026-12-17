using System.Diagnostics.CodeAnalysis;
using Frappe.Widgets.Domain.Calibrations;

namespace Frappe.Widgets.IntegrationTests.Calibrator;

[SuppressMessage(
    "Reliability",
    "FRAPPE1006",
    Justification = "A decorator of the port: whoever calls it is still checked."
)]
internal sealed class CrashingCalibrationGateway(ICalibrationGateway inner, GatewayCrashes crashes)
    : ICalibrationGateway
{
    public async Task<CalibrationOutcome> CalibrateAsync(CalibrationCall call, CancellationToken cancellationToken)
    {
        var outcome = await inner.CalibrateAsync(call, cancellationToken);
        crashes.AfterAnswer(call.WidgetId.Value);
        return outcome;
    }

    public async Task RevertAsync(CalibrationCall call, CancellationToken cancellationToken)
    {
        await inner.RevertAsync(call, cancellationToken);
        crashes.AfterAnswer(call.WidgetId.Value);
    }
}
