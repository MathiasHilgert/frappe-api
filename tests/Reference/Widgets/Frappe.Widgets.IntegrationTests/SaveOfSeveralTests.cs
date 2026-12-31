namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// A save sends all that changed at once, and each statement of it has its own time to wait. It is the connection that gives
/// up on the whole, and whoever asked is told the same as when one statement took too long.
/// </summary>
[ClassDataSource<HastyApp>(Shared = SharedType.PerClass)]
public sealed class SaveOfSeveralTests(HastyApp app)
{
    [Test]
    public async Task SaveThatTheConnectionGaveUpOn_IsNotRunAgain()
    {
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        var id = await client.AssembleAsync();
        var runs = 0;

        await using var holder = await Holder.HoldAsync(
            app,
            $"SELECT 1 FROM widgets.widgets WHERE id = '{id.Value}' FOR UPDATE"
        );
        var outcome = await client.ChangeWidgetAsync(id, widget =>
        {
            runs++;
            return widget.Archive(TimeProvider.System.GetUtcNow());
        });

        await Assert
            .That((outcome.Status, outcome.Error?.Code, runs))
            .IsEqualTo((TriggerStatus.Failed, PlatformErrors.WaitedTooLongCode, 1));
    }
}
