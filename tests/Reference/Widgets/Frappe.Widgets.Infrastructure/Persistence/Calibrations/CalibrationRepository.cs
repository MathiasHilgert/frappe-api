using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Calibrations;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.Infrastructure.Persistence.Calibrations;

internal sealed class CalibrationRepository(WidgetsDbContext context) : ICalibrationRepository
{
    public Task<Calibration?> GetAsync(CalibrationId id, CancellationToken cancellationToken) =>
        context.Calibrations.FirstOrDefaultAsync(calibration => calibration.Id == id, cancellationToken);

    public void Add(Calibration calibration) => context.Calibrations.Add(calibration);
}
