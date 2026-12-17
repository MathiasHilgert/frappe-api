using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Calibrations;

namespace Frappe.Widgets.Application.Calibrations.RunCalibration;

internal sealed class RecordCalibrationOutcomeHandler(ICalibrationRepository calibrations, TimeProvider time)
    : ICommandHandler<RecordCalibrationOutcome, Result>
{
    public async ValueTask<Result> Handle(RecordCalibrationOutcome command, CancellationToken cancellationToken)
    {
        var calibration = await calibrations.GetAsync(command.CalibrationId, cancellationToken);
        return calibration is null
            ? CalibrationErrors.NotFound(command.CalibrationId)
            : calibration.RecordOutcome(command.Outcome, time.GetUtcNow());
    }
}
