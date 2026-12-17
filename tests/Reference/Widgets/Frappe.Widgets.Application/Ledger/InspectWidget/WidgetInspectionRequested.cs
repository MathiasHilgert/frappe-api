using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Widgets.Application.Ledger.InspectWidget;

/// <summary>Module-private: asks this module to inspect a widget later, in its own unit of work.</summary>
[InternalMessage("inspection.requested")]
internal sealed record WidgetInspectionRequested(Guid WidgetId) : IInternalMessage;
