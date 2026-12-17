using Frappe.Platform.Contracts;

namespace Frappe.Widgets.Contracts.Events;

/// <summary>A widget was assembled. A fact: every one of them is processed.</summary>
[Event("widgets.widget.assembled")]
public sealed record WidgetAssembledV1(Guid WidgetId, string Name, int PartCount, DateTimeOffset AssembledAt)
    : IIntegrationEvent;
