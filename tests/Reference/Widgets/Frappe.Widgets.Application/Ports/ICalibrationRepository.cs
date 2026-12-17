using Frappe.Widgets.Domain.Calibrations;

namespace Frappe.Widgets.Application.Ports;

internal interface ICalibrationRepository
{
    Task<Calibration?> GetAsync(CalibrationId id, CancellationToken cancellationToken);

    void Add(Calibration calibration);
}
