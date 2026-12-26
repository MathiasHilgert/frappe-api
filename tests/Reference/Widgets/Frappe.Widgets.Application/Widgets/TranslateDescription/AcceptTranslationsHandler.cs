using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Application.Widgets.GetWidgetLabel;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.TranslateDescription;

internal sealed class AcceptTranslationsHandler(IWidgetRepository widgets, ICache cache, CacheKeys keys)
    : ICommandHandler<AcceptTranslations, Result<TranslatedText>>
{
    public async ValueTask<Result<TranslatedText>> Handle(
        AcceptTranslations command,
        CancellationToken cancellationToken
    )
    {
        var widget = await widgets.GetAsync(command.WidgetId, cancellationToken);
        if (widget is null)
            return WidgetErrors.NotFound(command.WidgetId);

        var accepted = widget.AcceptTranslations(command.Translations);
        if (accepted.IsSuccess)
            await cache.InvalidateAsync(WidgetLabelCache.KeyOf(keys, command.WidgetId), cancellationToken);

        return accepted;
    }
}
