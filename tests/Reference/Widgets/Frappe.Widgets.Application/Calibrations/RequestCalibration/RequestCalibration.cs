using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Calibrations;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Calibrations.RequestCalibration;

[Permission("widgets.widget.calibrate")]
internal sealed record RequestCalibration(WidgetId WidgetId) : ICommand<Result<CalibrationId>>;
