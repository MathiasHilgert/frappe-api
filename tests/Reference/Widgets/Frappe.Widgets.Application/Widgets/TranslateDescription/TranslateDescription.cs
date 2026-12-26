using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.TranslateDescription;

/// <summary>Translates the description now, to every language it lacks, and keeps what it gets.</summary>
[Permission("widgets.widget.describe")]
internal sealed record TranslateDescription(WidgetId WidgetId) : ICommand<Result<TranslatedDescription>>;
