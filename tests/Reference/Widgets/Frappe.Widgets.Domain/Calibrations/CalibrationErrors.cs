using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Domain.Calibrations;

internal static class CalibrationErrors
{
    public const string AlreadySettledCode = "widgets.calibration.already_settled";
    public const string NotCompletedCode = "widgets.calibration.not_completed";
    public const string NotFoundCode = "widgets.calibration.not_found";

    public static Error AlreadySettled(CalibrationId id) =>
        Error.Conflict(AlreadySettledCode, $"Calibration {id.Value} was already settled.");

    public static Error NotCompleted(CalibrationId id) =>
        Error.Conflict(NotCompletedCode, $"Calibration {id.Value} is not completed, so there is nothing to revert.");

    public static Error NotFound(CalibrationId id) =>
        Error.NotFound(NotFoundCode, $"Calibration {id.Value} was not found.");
}
