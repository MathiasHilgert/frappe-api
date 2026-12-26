using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.DeleteTranslation;

[Permission("widgets.widget.describe")]
internal sealed record DeleteTranslation(WidgetId WidgetId, Locale Language) : ICommand<Result>;
