using Frappe.Widgets.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A part of a command that is written before the rest of it, and committed with it.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class WriteFirstTests(WidgetsApp app)
{
    private static readonly DateTimeOffset Now = TimeProvider.System.GetUtcNow();

    [Test]
    public async Task Part_IsInTheDatabaseBeforeTheRest_AndEachIsToldOnce()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var (one, other) = (await client.AssembleAsync("One"), await client.AssembleAsync("Other"));
        var seen = 0;

        var outcome = await client.ChangeAsync(
            async (services, token) =>
            {
                var widgets = services.GetRequiredService<IWidgetRepository>();
                var mine = await widgets.GetAsync(one, token);
                var first = await services
                    .GetRequiredService<IWriteFirst>()
                    .RunAsync(async inner => (await widgets.GetAsync(other, inner))!.Archive(Now), token);
                seen = await services
                    .GetRequiredService<WidgetsDbContext>()
                    .Widgets.AsNoTracking()
                    .CountAsync(widget => widget.Id == other && widget.Status == WidgetStatus.Archived, token);
                return first.IsFailure ? first : mine!.Archive(Now);
            }
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert.That(seen).IsEqualTo(1);
        await Assert
            .That(
                await app.ScalarAsRuntimeAsync<string>(
                    tenant,
                    "SELECT string_agg(name || ' ' || status || ' ' || version, ', ' ORDER BY name) FROM widgets.widgets"
                )
            )
            .IsEqualTo("One archived 2, Other archived 2");
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<string>(
                    $"""
                    SELECT string_agg(targets::text, ', ')
                    FROM (
                        SELECT count(*) AS targets FROM platform.audit_targets AS target
                        JOIN platform.audit_entries AS entry ON entry.id = target.entry_id
                        WHERE target.tenant_id = '{tenant}' AND target.change = 'changed' GROUP BY entry.id
                    ) AS told
                    """
                )
            )
            .IsEqualTo("2");
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Failure_OfEither_LeavesNothingOfBoth(bool isOfThePart)
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();

        var outcome = await client.ChangeAsync(
            async (services, token) =>
            {
                var first = await services
                    .GetRequiredService<IWriteFirst>()
                    .RunAsync(
                        async inner =>
                        {
                            var widget = await services.GetRequiredService<IWidgetRepository>().GetAsync(id, inner);
                            var archived = widget!.Archive(Now);
                            return isOfThePart ? WidgetErrors.NoParts : archived;
                        },
                        token
                    );
                return first.IsFailure ? first : WidgetErrors.NoParts;
            }
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert
            .That(await app.ScalarAsRuntimeAsync<long>(tenant, "SELECT version FROM widgets.widgets"))
            .IsEqualTo(1);
    }

    /// <summary>It would be written with the part, and nobody would judge the version it had.</summary>
    [Test]
    public async Task ChangeMadeBeforeThePart_IsRefused()
    {
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        var id = await client.AssembleAsync();

        var act = async () =>
            await client.ChangeAsync(
                async (services, token) =>
                {
                    var widget = await services.GetRequiredService<IWidgetRepository>().GetAsync(id, token);
                    var archived = widget!.Archive(Now);
                    return archived.IsFailure
                        ? archived
                        : await services
                            .GetRequiredService<IWriteFirst>()
                            .RunAsync(_ => ValueTask.FromResult(Result.Success), token);
                }
            );

        await Assert.That(act).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task PartOfNoUnitOfWork_IsRefused()
    {
        await using var scope = app.Services.CreateAsyncScope();
        var first = scope.ServiceProvider.GetRequiredService<IWriteFirst>();

        await Assert
            .That(async () => await first.RunAsync(_ => ValueTask.FromResult(Result.Success), CancellationToken.None))
            .Throws<InvalidOperationException>();
    }
}
