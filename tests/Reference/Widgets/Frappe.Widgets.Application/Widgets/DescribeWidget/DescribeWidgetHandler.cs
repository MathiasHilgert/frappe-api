using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Application.Widgets.GetWidgetLabel;
using Frappe.Widgets.Application.Widgets.TranslateDescription;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.DescribeWidget;

internal sealed class DescribeWidgetHandler(
    IWidgetRepository widgets,
    DescriptionTranslator translator,
    ICache cache,
    CacheKeys keys
) : ICommandHandler<DescribeWidget, Result>
{
    public async ValueTask<Result> Handle(DescribeWidget command, CancellationToken cancellationToken)
    {
        var widget = await widgets.GetAsync(command.WidgetId, cancellationToken);
        if (widget is null)
            return WidgetErrors.NotFound(command.WidgetId);

        var before = widget.Description;
        var described = widget.Describe(command.Description);
        if (described.IsFailure)
            return described;

        await translator.AskAsync(widget, before, cancellationToken);
        await cache.InvalidateAsync(WidgetLabelCache.KeyOf(keys, command.WidgetId), cancellationToken);
        return Result.Success;
    }
}
