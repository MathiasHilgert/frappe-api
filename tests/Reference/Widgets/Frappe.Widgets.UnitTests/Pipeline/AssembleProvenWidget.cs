using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>A delicate change that needs a permission too.</summary>
[Permission("widgets.widget.assemble"), StepUp]
internal sealed record AssembleProvenWidget : ICommand<Result<WidgetId>>;
