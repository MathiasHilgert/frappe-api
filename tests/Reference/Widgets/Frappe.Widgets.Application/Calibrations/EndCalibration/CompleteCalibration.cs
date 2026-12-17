using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Calibrations.EndCalibration;

[System]
internal sealed record CompleteCalibration(WidgetId WidgetId) : ICommand<Result>;
