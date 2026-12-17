using Frappe.Platform.Application.Abstractions.Sagas;

namespace Frappe.Widgets.Application.Calibrations.CalibrateWidget;

internal sealed class CalibrateWidgetState : SagaState
{
    public Guid CalibrationId { get; set; }

    public Guid WidgetId { get; set; }

    public CalibrateWidgetStatus Status { get; set; }
}
