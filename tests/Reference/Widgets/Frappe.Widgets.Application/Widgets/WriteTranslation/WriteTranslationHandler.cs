using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Application.Widgets.GetWidgetLabel;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.WriteTranslation;

internal sealed class WriteTranslationHandler(IWidgetRepository widgets, ICache cache, CacheKeys keys)
    : ICommandHandler<WriteTranslation, Result>
{
    public async ValueTask<Result> Handle(WriteTranslation command, CancellationToken cancellationToken)
    {
        var widget = await widgets.GetAsync(command.WidgetId, cancellationToken);
        if (widget is null)
            return WidgetErrors.NotFound(command.WidgetId);

        var written = widget.WriteTranslation(command.Language, command.Text);
        if (written.IsFailure)
            return written;

        await cache.InvalidateAsync(WidgetLabelCache.KeyOf(keys, command.WidgetId), cancellationToken);
        return Result.Success;
    }
}
