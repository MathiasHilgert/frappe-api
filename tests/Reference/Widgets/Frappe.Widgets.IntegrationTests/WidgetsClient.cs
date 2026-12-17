namespace Frappe.Widgets.IntegrationTests;

/// <summary>What the tests do to widgets, through the real pipeline.</summary>
internal static class WidgetsClient
{
    public static readonly string[] Permissions =
    [
        "widgets.widget.assemble",
        "widgets.widget.archive",
        "widgets.widget.describe",
        "widgets.widget.photograph",
        "widgets.widget.replace",
        "widgets.widget.view",
        "widgets.widget.inspect",
        "widgets.widget.calibrate",
        "widgets.calibration.revert",
    ];

    public static FrappeClient WidgetsClientFor(this WidgetsApp app, TenantId tenant) =>
        app.ClientFor(tenant, Permissions);

    public static async Task<WidgetId> AssembleAsync(this FrappeClient client, string name = "Sprocket", int parts = 2)
    {
        WidgetPartDraft[] drafts =
        [
            .. Enumerable
                .Range(1, parts)
                .Select(index => new WidgetPartDraft(Name($"Bolt {index}"), Quantity.Create(4).Value)),
        ];
        var outcome = await client.SendAsync<AssembleWidget, Result<WidgetId>>(new(Name(name), drafts));
        return outcome.Status == TriggerStatus.Succeeded
            ? outcome.Value!.Value
            : throw new InvalidOperationException($"Assembling '{name}' ended as {outcome.Status}.");
    }

    public static ValueTask<TriggerOutcome<Result<WidgetResponse>>> GetAsync(this FrappeClient client, WidgetId id) =>
        client.AskAsync<GetWidget, Result<WidgetResponse>>(new(id));

    /// <summary>Runs a body in a read-write unit of work, in place of a command handler.</summary>
    public static ValueTask<TriggerOutcome<Result>> ChangeAsync(
        this FrappeClient client,
        Func<IServiceProvider, CancellationToken, ValueTask<Result>> body
    ) => client.RunAsync<AssembleWidget, ICommandHandler<AssembleWidget, Result<WidgetId>>, Result>(body);

    /// <summary>Loads a widget, changes it and commits, like a command handler would.</summary>
    public static ValueTask<TriggerOutcome<Result>> ChangeWidgetAsync(
        this FrappeClient client,
        WidgetId id,
        Func<Widget, Result> change
    ) =>
        client.ChangeAsync(
            async (services, token) =>
            {
                var widget = await services.GetRequiredService<IWidgetRepository>().GetAsync(id, token);
                return widget is null ? WidgetErrors.NotFound(id) : change(widget);
            }
        );

    /// <summary>Runs a body in a read-only unit of work, in place of a query handler.</summary>
    public static ValueTask<TriggerOutcome<Result>> ReadAsync(
        this FrappeClient client,
        Func<IServiceProvider, CancellationToken, ValueTask<Result>> body
    ) => client.RunAsync<GetWidget, IQueryHandler<GetWidget, Result<WidgetResponse>>, Result>(body);

    /// <summary>The kinds of the ledger lines of one widget, sorted. A message handled twice shows twice.</summary>
    public static async Task<string[]> LedgerAsync(this WidgetsApp app, TenantId tenant, Guid widgetId)
    {
        var kinds = await app.ScalarAsRuntimeAsync<string>(
            tenant,
            $"SELECT coalesce(string_agg(kind, ',' ORDER BY kind), '') FROM widgets.ledger_entries WHERE widget_id = '{widgetId:D}'"
        );
        return kinds!.Split(',', StringSplitOptions.RemoveEmptyEntries);
    }

    public static WidgetName Name(string value) => WidgetName.Create(value).Value;
}
