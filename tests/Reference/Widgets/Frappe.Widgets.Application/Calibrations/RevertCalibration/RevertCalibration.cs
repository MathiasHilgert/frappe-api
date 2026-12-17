using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Calibrations;

namespace Frappe.Widgets.Application.Calibrations.RevertCalibration;

[System, Requires<ICalibrationGateway>]
internal sealed record RevertCalibration(CalibrationId CalibrationId) : ICommand<Result>;
