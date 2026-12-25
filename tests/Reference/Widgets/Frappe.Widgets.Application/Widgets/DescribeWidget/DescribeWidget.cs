using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.DescribeWidget;

[Permission("widgets.widget.describe")]
internal sealed record DescribeWidget(WidgetId WidgetId, TranslatedText Description) : ICommand<Result>;
