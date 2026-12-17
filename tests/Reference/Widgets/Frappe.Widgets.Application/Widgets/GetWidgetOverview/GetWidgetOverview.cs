using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Contracts;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.GetWidgetOverview;

/// <summary>The query behind the facade: the use case that calls it already authorized its caller.</summary>
[System]
internal sealed record GetWidgetOverview(WidgetId WidgetId) : IQuery<Result<WidgetOverview>>;
