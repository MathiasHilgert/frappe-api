using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Widgets.IntegrationTests.Workshops;

/// <summary>Whoever is signed in assembles a widget in a business the server finds for them.</summary>
[Self]
internal sealed record OpenWorkshop(WidgetName Name, ContactEmail Contact) : ICommand<Result<WidgetId>>;
