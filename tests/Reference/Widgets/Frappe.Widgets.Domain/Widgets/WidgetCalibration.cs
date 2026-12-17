namespace Frappe.Widgets.Domain.Widgets;

/// <summary>Where a widget stands with its calibration, independent of whether it is archived.</summary>
internal enum WidgetCalibration
{
    None = 0,
    Running = 1,
    Calibrated = 2,
}
