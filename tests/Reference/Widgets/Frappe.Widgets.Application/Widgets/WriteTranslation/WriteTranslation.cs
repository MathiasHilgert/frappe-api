using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.WriteTranslation;

[Permission("widgets.widget.describe")]
internal sealed record WriteTranslation(WidgetId WidgetId, Locale Language, TranslatableText Text) : ICommand<Result>;
