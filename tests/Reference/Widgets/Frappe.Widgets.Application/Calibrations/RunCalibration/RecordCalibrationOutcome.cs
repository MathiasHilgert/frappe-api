using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Calibrations;

namespace Frappe.Widgets.Application.Calibrations.RunCalibration;

[System]
internal sealed record RecordCalibrationOutcome(CalibrationId CalibrationId, CalibrationOutcome Outcome)
    : ICommand<Result>;
