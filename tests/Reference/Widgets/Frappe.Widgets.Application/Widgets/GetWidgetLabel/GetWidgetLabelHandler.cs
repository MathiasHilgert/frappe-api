using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.GetWidgetLabel;

internal sealed class GetWidgetLabelHandler(
    IGetWidgetLabelQueryService labels,
    ICache cache,
    CacheKeys keys,
    ICurrentLocale current
) : IQueryHandler<GetWidgetLabel, Result<WidgetLabelResponse>>
{
    public async ValueTask<Result<WidgetLabelResponse>> Handle(
        GetWidgetLabel query,
        CancellationToken cancellationToken
    )
    {
        var label = await cache.GetOrCreateAsync(
            WidgetLabelCache.KeyOf(keys, query.WidgetId),
            token => ReadAsync(query.WidgetId, token),
            WidgetLabelCache.Lifetime,
            cancellationToken
        );
        return label is null ? WidgetErrors.NotFound(query.WidgetId) : label;
    }

    private async ValueTask<WidgetLabelResponse?> ReadAsync(WidgetId widgetId, CancellationToken cancellationToken)
    {
        var label = await labels.GetAsync(widgetId, cancellationToken);
        if (label is null)
            return null;

        var text = label.Description;
        return new(widgetId.Value, label.Name, text?.For(current.Reader), text?.LanguageFor(current.Reader).Value);
    }
}
