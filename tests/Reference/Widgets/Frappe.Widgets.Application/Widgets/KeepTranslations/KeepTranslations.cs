using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.KeepTranslations;

/// <summary>Keeps what a machine made of a description on its own.</summary>
[System]
internal sealed record KeepTranslations(WidgetId WidgetId, IReadOnlyList<MachineTranslation> Translations)
    : ICommand<Result>;
