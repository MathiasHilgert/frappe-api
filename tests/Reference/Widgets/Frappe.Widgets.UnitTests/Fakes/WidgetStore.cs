namespace Frappe.Widgets.UnitTests.Fakes;

/// <summary>What has been committed. It outlives every unit of work, like the database.</summary>
internal sealed class WidgetStore
{
    public List<Widget> Committed { get; } = [];
}
