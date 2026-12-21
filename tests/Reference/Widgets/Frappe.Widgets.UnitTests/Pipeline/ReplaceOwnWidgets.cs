using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>A delicate change of what is one's own.</summary>
[Self, StepUp]
internal sealed record ReplaceOwnWidgets : ICommand<Result<WidgetId>>;
