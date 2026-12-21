using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>What is one's own.</summary>
[Self]
internal sealed record ReadOwnWidgets : ICommand<Result<WidgetId>>;
