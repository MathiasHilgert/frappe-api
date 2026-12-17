namespace Frappe.Widgets.UnitTests.Fakes;

internal sealed class FakeGetWidgetQueryService(params WidgetResponse[] widgets) : IGetWidgetQueryService
{
    public Task<WidgetResponse?> GetAsync(WidgetId widgetId, CancellationToken cancellationToken) =>
        Task.FromResult(widgets.FirstOrDefault(widget => widget.Id == widgetId.Value));
}
