using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>A message that declares a dependency it cannot work without.</summary>
[Permission("widgets.widget.assemble"), Requires<IWidgetRepository>]
internal sealed record AssembleCheckedWidget : ICommand<Result>;
