using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Calibrations;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Calibrations.RevertCalibration;

[Permission("widgets.calibration.revert"), StepUp]
internal sealed record RequestRevert(CalibrationId CalibrationId) : ICommand<Result<WidgetId>>;
