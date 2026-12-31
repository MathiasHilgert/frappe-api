using Frappe.Widgets.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// Two that wait for each other: PostgreSQL ends one of them, which did nothing wrong. It is run again, and leaves what
/// a run that found nobody leaves.
/// </summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(nameof(MigratorTests))]
public sealed class DeadlockTests(WidgetsApp app)
{
    [Test]
    public async Task SaveThatADeadlockEnds_IsRunAgain_AndNothingOfItIsDoneTwice()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var (wanted, held) = (await client.AssembleAsync("Wanted"), await client.AssembleAsync("Held"));
        await using Rival rival = new(app);
        await rival.HoldAsync(wanted);
        using MetricRecorder counted = new("frappe.widgets.widget.archived");
        var (runs, afterCommits) = (0, 0);

        var outcome = await client.ChangeAsync(
            async (services, token) =>
            {
                runs++;
                services.GetRequiredService<IAfterCommit>().Run(() => afterCommits++);
                var widget = await services.GetRequiredService<IWidgetRepository>().GetAsync(wanted, token);
                if (runs == 1)
                {
                    var context = services.GetRequiredService<WidgetsDbContext>();
                    await context
                        .Database.SqlQuery<Guid>($"SELECT id FROM widgets.widgets WHERE id = {held.Value} FOR UPDATE")
                        .ToListAsync(token);
                    await rival.WaitForAsync(held);
                }

                // The save waits for the row the rival has, and the rival already waits for this one.
                return widget!.Archive(TimeProvider.System.GetUtcNow());
            }
        );

        await Assert.That(outcome.Error).IsNull();
        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert.That(runs).IsEqualTo(2);
        await Assert.That(afterCommits).IsEqualTo(1);
        await Assert.That(counted.Measurements).Count().IsEqualTo(1);
        await Assert
            .That(
                await app.ScalarAsRuntimeAsync<long>(
                    tenant,
                    $"SELECT version FROM widgets.widgets WHERE id = '{wanted.Value:D}'"
                )
            )
            .IsEqualTo(2);
        await Assert
            .That(
                await app.ScalarAsRuntimeAsync<long>(
                    tenant,
                    $"SELECT count(*) FROM platform.audit_targets WHERE id = '{wanted.Value:D}' AND change = 'changed'"
                )
            )
            .IsEqualTo(1);
        await FrappeApp.WaitUntilAsync(
            async () => (await app.LedgerAsync(tenant, wanted.Value)).Contains("status:archived"),
            "others heard that it was archived"
        );
        await Assert
            .That(await app.LedgerAsync(tenant, wanted.Value))
            .IsEquivalentTo(["assembled", "status:active", "status:archived"]);
    }

    /// <summary>Somebody else, who takes the same rows in the other order.</summary>
    private sealed class Rival(WidgetsApp app) : IAsyncDisposable
    {
        private readonly NpgsqlConnection _connection = new(app.OwnerConnectionString);
        private NpgsqlTransaction? _transaction;
        private Task? _work;

        public async Task HoldAsync(WidgetId id)
        {
            await _connection.OpenAsync();
            await using (NpgsqlCommand command = new("SET deadlock_timeout = '10min'", _connection))
            {
                // Whoever waits looks for a deadlock once, after a moment: this one never does, so it is the other who
                // is ended.
                await command.ExecuteNonQueryAsync();
            }

            _transaction = await _connection.BeginTransactionAsync();
            await TakeAsync(id);
        }

        /// <summary>
        /// Asks for a row that somebody has, and returns once it waits for it. When it is given, it lets go of all.
        /// </summary>
        public async Task WaitForAsync(WidgetId id)
        {
            _work = TakeAndLetGoAsync(id);
            await FrappeApp.WaitUntilAsync(
                () =>
                    app.ScalarAsOwnerAsync<bool>(
                        $"SELECT EXISTS (SELECT FROM pg_locks WHERE pid = {_connection.ProcessID} AND NOT granted)"
                    ),
                "the rival waits"
            );
        }

        public async ValueTask DisposeAsync()
        {
            if (_work is not null)
                await _work;

            await _connection.DisposeAsync();
        }

        private async Task TakeAndLetGoAsync(WidgetId id)
        {
            await TakeAsync(id);
            await _transaction!.RollbackAsync();
        }

        private async Task TakeAsync(WidgetId id)
        {
            await using NpgsqlCommand command = new(
                "SELECT 1 FROM widgets.widgets WHERE id = $1 FOR UPDATE",
                _connection,
                _transaction
            );
            command.Parameters.Add(new() { Value = id.Value });
            await command.ExecuteNonQueryAsync();
        }
    }
}
