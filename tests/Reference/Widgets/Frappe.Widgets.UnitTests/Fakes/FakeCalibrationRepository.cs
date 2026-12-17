using Frappe.Widgets.Domain.Calibrations;

namespace Frappe.Widgets.UnitTests.Fakes;

internal sealed class FakeCalibrationRepository : ICalibrationRepository
{
    private readonly Dictionary<CalibrationId, Calibration> _calibrations = [];

    public Task<Calibration?> GetAsync(CalibrationId id, CancellationToken cancellationToken) =>
        Task.FromResult(_calibrations.GetValueOrDefault(id));

    public void Add(Calibration calibration) => _calibrations.Add(calibration.Id, calibration);
}
