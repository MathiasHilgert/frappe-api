namespace Frappe.Widgets.IntegrationTests;

/// <summary>A host whose statements take two seconds at most.</summary>
public sealed class ImpatientApp : WidgetsApp
{
    protected override bool RunsMessaging => false;

    protected override Task PrepareAsync(IDictionary<string, string?> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings["Persistence:StatementTimeout"] = "00:00:02";
        return Task.CompletedTask;
    }
}
