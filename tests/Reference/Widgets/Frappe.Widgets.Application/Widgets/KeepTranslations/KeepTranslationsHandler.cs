using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Application.Widgets.GetWidgetLabel;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.KeepTranslations;

internal sealed class KeepTranslationsHandler(IWidgetRepository widgets, ICache cache, CacheKeys keys)
    : ICommandHandler<KeepTranslations, Result>
{
    public async ValueTask<Result> Handle(KeepTranslations command, CancellationToken cancellationToken)
    {
        var widget = await widgets.GetAsync(command.WidgetId, cancellationToken);
        if (widget is null)
            return WidgetErrors.NotFound(command.WidgetId);

        var kept = widget.KeepTranslations(command.Translations);
        if (kept.IsSuccess)
            await cache.InvalidateAsync(WidgetLabelCache.KeyOf(keys, command.WidgetId), cancellationToken);

        return kept;
    }
}
