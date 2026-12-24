using Frappe.Platform.Application.Abstractions.Sagas;
using Frappe.Platform.Domain;

namespace Frappe.Widgets.Application.Calibrations.CalibrateWidget;

[NotAudited("How far a process got. What each step changes is recorded.")]
internal sealed class CalibrateWidgetState : SagaState
{
    public Guid CalibrationId { get; set; }

    public Guid WidgetId { get; set; }

    public CalibrateWidgetStatus Status { get; set; }
}
