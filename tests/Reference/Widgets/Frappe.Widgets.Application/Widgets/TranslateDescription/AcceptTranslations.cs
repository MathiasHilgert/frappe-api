using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.TranslateDescription;

/// <summary>Keeps what a machine made of a description because a person asked.</summary>
[System]
internal sealed record AcceptTranslations(WidgetId WidgetId, IReadOnlyList<MachineTranslation> Translations)
    : ICommand<Result<TranslatedText>>;
