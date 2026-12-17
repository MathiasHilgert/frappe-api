using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Calibrations;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Calibrations.CancelCalibration;

[System]
internal sealed record CancelCalibration(CalibrationId CalibrationId, WidgetId WidgetId) : ICommand<Result>;
