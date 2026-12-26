using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.GetDescription;

internal sealed class GetDescriptionHandler(IGetDescriptionQueryService descriptions)
    : IQueryHandler<GetDescription, Result<DescriptionResponse>>
{
    public async ValueTask<Result<DescriptionResponse>> Handle(
        GetDescription query,
        CancellationToken cancellationToken
    ) =>
        await descriptions.GetAsync(query.WidgetId, cancellationToken) switch
        {
            null => WidgetErrors.NotFound(query.WidgetId),
            { Text: null } => WidgetErrors.NoDescription(query.WidgetId),
            { Text: { } text, Version: var version } => DescriptionResponse.Of(text, version),
        };
}
