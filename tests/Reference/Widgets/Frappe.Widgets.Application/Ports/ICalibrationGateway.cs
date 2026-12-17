using Frappe.Platform.Application.Abstractions;
using Frappe.Widgets.Domain.Calibrations;

namespace Frappe.Widgets.Application.Ports;

/// <summary>The provider that calibrates widgets. Neither call can be rolled back.</summary>
internal interface ICalibrationGateway
{
    [SideEffect]
    Task<CalibrationOutcome> CalibrateAsync(CalibrationCall call, CancellationToken cancellationToken);

    [SideEffect]
    Task RevertAsync(CalibrationCall call, CancellationToken cancellationToken);
}
