using Frappe.Platform.Contracts;

namespace Frappe.Widgets.Contracts.Events;

/// <summary>The current status of a widget. Snapshot-style: a consumer may keep only the latest one.</summary>
[Event("widgets.widget.status_changed")]
public sealed record WidgetStatusChangedV1(Guid WidgetId, string Status, DateTimeOffset ChangedAt) : IIntegrationEvent;
