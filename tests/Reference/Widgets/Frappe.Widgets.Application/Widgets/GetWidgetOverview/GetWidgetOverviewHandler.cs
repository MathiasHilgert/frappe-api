using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Contracts;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.GetWidgetOverview;

internal sealed class GetWidgetOverviewHandler(IGetWidgetOverviewQueryService widgets)
    : IQueryHandler<GetWidgetOverview, Result<WidgetOverview>>
{
    public async ValueTask<Result<WidgetOverview>> Handle(GetWidgetOverview query, CancellationToken cancellationToken)
    {
        var overview = await widgets.GetAsync(query.WidgetId, cancellationToken);
        return overview is null ? WidgetErrors.NotFound(query.WidgetId) : overview;
    }
}
