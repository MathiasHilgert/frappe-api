using Frappe.Platform.Contracts;

namespace Frappe.Widgets.Contracts.Commands;

/// <summary>Asks the Widgets module to archive a widget.</summary>
[Command("widgets.widget.archive")]
public sealed record ArchiveWidgetV1(Guid WidgetId) : IIntegrationCommand;
