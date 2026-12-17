using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Calibrations;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Calibrations.RunCalibration;

[System, Requires<ICalibrationGateway>]
internal sealed record RunCalibration(CalibrationId CalibrationId, WidgetId WidgetId, bool Expired) : ICommand<Result>;
