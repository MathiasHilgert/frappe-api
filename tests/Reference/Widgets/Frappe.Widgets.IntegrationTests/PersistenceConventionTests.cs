using Frappe.Platform.Persistence;
using Frappe.Widgets.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Npgsql;

namespace Frappe.Widgets.IntegrationTests;

[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class PersistenceConventionTests(WidgetsApp app)
{
    [Test]
    public async Task EveryQuery_CarriesTheTenantPredicate()
    {
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        var sql = string.Empty;

        await client.ReadAsync(
            (services, _) =>
            {
                sql = services.GetRequiredService<WidgetsDbContext>().Widgets.ToQueryString();
                return ValueTask.FromResult(Result.Success);
            }
        );

        await Assert.That(sql).Contains("w.tenant_id = @");
    }

    [Test]
    public async Task NewAggregate_StartsAtVersionOne()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();

        await Assert.That(await VersionAsync(tenant, id)).IsEqualTo(1);
    }

    [Test]
    public async Task ChangingOnlyAChild_IncrementsTheRootVersionOnce()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync(parts: 3);

        var outcome = await client.ChangeWidgetAsync(id, widget =>
        {
            // Two children change in one unit of work: the root's version still moves by one.
            var first = widget.ChangePartQuantity(widget.Parts[0].Id, Quantity.Create(9).Value);
            var second = widget.ChangePartQuantity(widget.Parts[1].Id, Quantity.Create(7).Value);
            return first.IsFailure ? first : second;
        });

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert.That(await VersionAsync(tenant, id)).IsEqualTo(2);
        await Assert
            .That(
                await app.ScalarAsRuntimeAsync<long>(
                    tenant,
                    $"SELECT sum(quantity) FROM widgets.widget_parts WHERE widget_id = '{id.Value:D}'"
                )
            )
            .IsEqualTo(9 + 7 + 4);
    }

    /// <summary>Comparing every entity with what was loaded is what a big save would spend its time on, so it is done once.</summary>
    [Test]
    public async Task UnitOfWork_ComparesWhatItLoadedOnce_AndLeavesTheContextAsItWas()
    {
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        var id = await client.AssembleAsync();
        var compared = 0;
        ChangeTracker? tracker = null;

        var outcome = await client.ChangeAsync(
            async (services, token) =>
            {
                tracker = services.GetRequiredService<WidgetsDbContext>().ChangeTracker;
                var widget = await services.GetRequiredService<IWidgetRepository>().GetAsync(id, token);
                tracker.DetectingAllChanges += (_, _) => compared++;
                return widget!.Archive(TimeProvider.System.GetUtcNow());
            }
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert.That(compared).IsEqualTo(1);
        await Assert.That(tracker!.AutoDetectChangesEnabled).IsTrue();
    }

    [Test]
    public async Task LoadingWithoutChanging_LeavesTheVersionAlone()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();

        var outcome = await client.ChangeWidgetAsync(id, _ => Result.Success);

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert.That(await VersionAsync(tenant, id)).IsEqualTo(1);
    }

    [Test]
    public async Task FailedHandler_LeavesNothingBehind()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();

        var outcome = await client.ChangeWidgetAsync(id, widget =>
        {
            var archived = widget.Archive(TimeProvider.System.GetUtcNow());
            return archived.IsFailure ? archived : WidgetErrors.NoParts;
        });

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(await VersionAsync(tenant, id)).IsEqualTo(1);
        await Assert.That(await StatusAsync(tenant, id)).IsEqualTo("active");
    }

    // Holds a transaction open while another one runs, so it must not overlap the tests that alter tables.
    [Test]
    [NotInParallel(nameof(MigratorTests))]
    public async Task ConcurrentChange_OfTheSameAggregate_ReturnsAConflict()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();

        var outcome = await client.ChangeAsync(
            async (services, token) =>
            {
                var widget = await services.GetRequiredService<IWidgetRepository>().GetAsync(id, token);

                // Someone else changes and commits the widget while this unit of work still holds the old version.
                var winner = await client.ChangeWidgetAsync(id, other =>
                    other.ChangePartQuantity(other.Parts[0].Id, Quantity.Create(2).Value)
                );
                return winner.Status == TriggerStatus.Succeeded
                    ? widget!.Archive(TimeProvider.System.GetUtcNow())
                    : WidgetErrors.NoParts;
            }
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(outcome.Error).IsEqualTo(PersistenceErrors.ConcurrencyConflict);
        await Assert.That(await StatusAsync(tenant, id)).IsEqualTo("active");
        await Assert.That(await VersionAsync(tenant, id)).IsEqualTo(2);
    }

    [Test]
    public async Task AuditColumns_RecordWhoCreatedAndWhoLastChanged()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();

        var archived = await app.SystemFor(tenant)
            .ChangeWidgetAsync(id, widget => widget.Archive(TimeProvider.System.GetUtcNow()));

        await Assert.That(archived.Status).IsEqualTo(TriggerStatus.Succeeded);

        var audit = await app.ScalarAsRuntimeAsync<string>(
            tenant,
            $"SELECT created_by || '/' || modified_by || '/' || (modified_at >= created_at)::text FROM widgets.widgets WHERE id = '{id.Value:D}'"
        );
        await Assert.That(audit).IsEqualTo("user-1/system/true");
    }

    [Test]
    public async Task EnumState_IsStoredAsItsSnakeCaseName()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();

        await client.ChangeWidgetAsync(id, widget => widget.Archive(TimeProvider.System.GetUtcNow()));

        await Assert.That(await StatusAsync(tenant, id)).IsEqualTo("archived");
        await Assert.That((await client.GetAsync(id)).Value!.Value.Status).IsEqualTo("archived");
    }

    [Test]
    public async Task NamedConstraintViolation_BecomesItsTypedError()
    {
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        await client.AssembleAsync("Taken");

        // The handler's own check is skipped, as when two requests race past it: the database constraint decides.
        var outcome = await client.ChangeAsync(
            (services, _) =>
            {
                var widget = Widget
                    .Assemble(WidgetsClient.Name("Taken"), [Part()], TimeProvider.System.GetUtcNow())
                    .Value;
                services.GetRequiredService<IWidgetRepository>().Add(widget);
                return ValueTask.FromResult(Result.Success);
            }
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(outcome.Error).IsEqualTo(WidgetErrors.NameTaken);
    }

    [Test]
    public async Task UnmappedConstraintViolation_IsABugAndThrows()
    {
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        var tooLong = WidgetName.FromStorage(new string('x', WidgetName.MaxLength + 1));

        var act = async () =>
            await client.ChangeAsync(
                (services, _) =>
                {
                    var widget = Widget.Assemble(tooLong, [Part()], TimeProvider.System.GetUtcNow()).Value;
                    services.GetRequiredService<IWidgetRepository>().Add(widget);
                    return ValueTask.FromResult(Result.Success);
                }
            );

        await Assert.That(act).Throws<DbUpdateException>();
    }

    [Test]
    public async Task Query_CannotWrite()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);

        var act = async () =>
            await client.ReadAsync(
                (services, _) =>
                {
                    var widget = Widget
                        .Assemble(WidgetsClient.Name("Sneaky"), [Part()], TimeProvider.System.GetUtcNow())
                        .Value;
                    services.GetRequiredService<IWidgetRepository>().Add(widget);
                    return ValueTask.FromResult(Result.Success);
                }
            );

        var exception = await Assert.That(act).Throws<DbUpdateException>();
        await Assert
            .That((exception!.InnerException as PostgresException)?.SqlState)
            .IsEqualTo(PostgresErrorCodes.ReadOnlySqlTransaction);
        await Assert
            .That(await app.ScalarAsRuntimeAsync<long>(tenant, "SELECT count(*) FROM widgets.widgets"))
            .IsEqualTo(0);
    }

    /// <summary>What it reads in several statements fits together, whatever others do in between.</summary>
    [Test]
    public async Task Query_SeesOneMoment_HoweverManyStatementsItTakes()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync("Bolt");

        List<int> seen = [];
        await client.ReadAsync(
            async (services, cancellationToken) =>
            {
                var widgets = services.GetRequiredService<WidgetsDbContext>().Widgets.AsNoTracking();
                seen.Add(await widgets.CountAsync(cancellationToken));
                await app.ExecuteAsOwnerAsync($"DELETE FROM widgets.widgets WHERE id = '{id.Value}'");
                seen.Add(await widgets.CountAsync(cancellationToken));
                return Result.Success;
            }
        );

        await Assert.That((seen[0], seen[1])).IsEqualTo((1, 1));
    }

    [Test]
    public async Task TransientDatabaseFailure_RerunsTheTriggerInAFreshUnitOfWork()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var attempts = 0;

        var outcome = await client.ChangeAsync(
            (services, _) =>
            {
                attempts++;
                var widget = Widget
                    .Assemble(WidgetsClient.Name("Retried"), [Part()], TimeProvider.System.GetUtcNow())
                    .Value;
                services.GetRequiredService<IWidgetRepository>().Add(widget);
                return attempts == 1
                    ? throw new NpgsqlException("The connection was lost.", new IOException("Broken pipe."))
                    : ValueTask.FromResult(Result.Success);
            }
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert.That(attempts).IsEqualTo(2);
        await Assert
            .That(await app.ScalarAsRuntimeAsync<long>(tenant, "SELECT count(*) FROM widgets.widgets"))
            .IsEqualTo(1);
    }

    [Test]
    public async Task ConnectionKilledMidTransaction_RerunsTheTriggerOnANewConnection()
    {
        var tenant = await app.NewTenantAsync();
        var client = app.WidgetsClientFor(tenant);
        var attempts = 0;

        var outcome = await client.ChangeAsync(
            async (services, token) =>
            {
                attempts++;
                var context = services.GetRequiredService<WidgetsDbContext>();
                var widget = Widget
                    .Assemble(WidgetsClient.Name("Survivor"), [Part()], TimeProvider.System.GetUtcNow())
                    .Value;
                services.GetRequiredService<IWidgetRepository>().Add(widget);
                if (attempts == 1)
                {
                    var backend = await context
                        .Database.SqlQuery<int>($"SELECT pg_backend_pid() AS \"Value\"")
                        .SingleAsync(token);
                    await app.ExecuteAsOwnerAsync($"SELECT pg_terminate_backend({backend})");
                }

                // On the first attempt this runs on a connection the server has already closed.
                await context.Widgets.CountAsync(token);
                return Result.Success;
            }
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert.That(attempts).IsEqualTo(2);
        await Assert
            .That(await app.ScalarAsRuntimeAsync<long>(tenant, "SELECT count(*) FROM widgets.widgets"))
            .IsEqualTo(1);
    }

    private static WidgetPartDraft Part() => new(WidgetsClient.Name("Bolt"), Quantity.Create(1).Value);

    private Task<long> VersionAsync(TenantId tenant, WidgetId id) =>
        app.ScalarAsRuntimeAsync<long>(tenant, $"SELECT version FROM widgets.widgets WHERE id = '{id.Value:D}'");

    private Task<string?> StatusAsync(TenantId tenant, WidgetId id) =>
        app.ScalarAsRuntimeAsync<string>(tenant, $"SELECT status FROM widgets.widgets WHERE id = '{id.Value:D}'");
}
