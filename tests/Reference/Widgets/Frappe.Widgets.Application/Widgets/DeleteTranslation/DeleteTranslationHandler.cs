using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Application.Widgets.GetWidgetLabel;
using Frappe.Widgets.Application.Widgets.TranslateDescription;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.DeleteTranslation;

internal sealed class DeleteTranslationHandler(
    IWidgetRepository widgets,
    DescriptionTranslator translator,
    ICache cache,
    CacheKeys keys
) : ICommandHandler<DeleteTranslation, Result>
{
    public async ValueTask<Result> Handle(DeleteTranslation command, CancellationToken cancellationToken)
    {
        var widget = await widgets.GetAsync(command.WidgetId, cancellationToken);
        if (widget is null)
            return WidgetErrors.NotFound(command.WidgetId);

        var before = widget.Description;
        var deleted = widget.DeleteTranslation(command.Language);
        if (deleted.IsFailure)
            return deleted;

        await translator.AskAsync(widget, before, cancellationToken);
        await cache.InvalidateAsync(WidgetLabelCache.KeyOf(keys, command.WidgetId), cancellationToken);
        return Result.Success;
    }
}
