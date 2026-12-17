using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Calibrations;

namespace Frappe.Widgets.Application.Calibrations.RevertCalibration;

internal sealed class RecordRevertHandler(ICalibrationRepository calibrations, TimeProvider time)
    : ICommandHandler<RecordRevert, Result>
{
    public async ValueTask<Result> Handle(RecordRevert command, CancellationToken cancellationToken)
    {
        var calibration = await calibrations.GetAsync(command.CalibrationId, cancellationToken);
        return calibration is null
            ? CalibrationErrors.NotFound(command.CalibrationId)
            : calibration.RecordRevert(time.GetUtcNow());
    }
}
