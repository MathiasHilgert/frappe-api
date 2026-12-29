using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Scheduling;
using Frappe.Platform.Testing;
using Npgsql;

namespace Frappe.Branches.IntegrationTests.Branches;

/// <summary>
/// The job that writes down the branches whose last day ended. It runs in every business there is, so it has a platform of its own: in the
/// one of the others it would close branches in the middle of their tests.
/// </summary>
[NotInParallel(nameof(SettleBranchesTests))]
[ClassDataSource<BranchesApp>(Shared = SharedType.PerClass)]
public sealed class SettleBranchesTests(BranchesApp app)
{
    private static readonly DateTimeOffset Start = TimeProvider.System.GetUtcNow();
    private static int ticks;

    [Test]
    public async Task BranchWhoseLastDayEnded_IsClosedOnce_SinceItEnded_AndLeavesItsName()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var ended = await client.WorkingAsync("Terminada");
        var last = await client.WorkingAsync("Hoy");
        var going = await client.WorkingAsync("Sigue");
        await LastDayAsync(ended.Id(), -3);
        await LastDayAsync(last.Id(), 1);

        // The Worker does it, business by business: the second one finds nothing left of the first.
        await RunAsync();
        await FrappeApp.WaitUntilAsync(async () => await ClosedAsync(business) > 0, "a branch closed by its last day");
        var again = await client.WorkingAsync("Otra vez");
        await LastDayAsync(again.Id(), -2);
        await RunAsync();
        await FrappeApp.WaitUntilAsync(async () => await ClosedAsync(business) > 1, "the one that ended after");

        await Assert
            .That((await client.JsonAsync("branches?closed=true")).GetProperty("items").GetArrayLength())
            .IsEqualTo(2);
        await Assert.That((await client.JsonAsync($"branches/{ended.Id()}")).Text("state")).IsEqualTo("closedForGood");
        await Assert.That((await client.JsonAsync($"branches/{last.Id()}")).Text("state")).IsEqualTo("inService");
        await Assert.That((await client.JsonAsync($"branches/{going.Id()}")).Text("state")).IsEqualTo("inService");
        await Assert.That(await ClosedAsync(business)).IsEqualTo(2);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<bool>(
                    $"SELECT closed_for_good_at = (last_day + 1 + time '05:00') AT TIME ZONE 'America/Argentina/Buenos_Aires' FROM branches.branches WHERE id = '{ended.Id()}'"
                )
            )
            .IsTrue();
        using var another = await client.CreateAsync("Terminada");
        await Assert.That(another.IsSuccessStatusCode).IsTrue();
    }

    /// <summary>One that somebody holds is left for the next tick, and stops neither the others nor another business.</summary>
    [Test]
    public async Task BranchThatSomebodyHolds_IsLeftForTheNextTime_AndStopsNobodyElse()
    {
        var (one, two) = (await app.NewTenantAsync(), await app.NewTenantAsync());
        using var client = app.Owner(one);
        using var other = app.Owner(two);
        var (held, free, foreign) = (
            await client.WorkingAsync("Ocupada"),
            await client.WorkingAsync("Libre"),
            await other.WorkingAsync("Ajena")
        );
        foreach (var branch in new[] { held, free, foreign })
            await LastDayAsync(branch.Id(), -2);

        await using (var connection = new NpgsqlConnection(app.OwnerConnectionString))
        {
            await connection.OpenAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await using var hold = new NpgsqlCommand(
                "SELECT 1 FROM branches.branches WHERE id = $1 FOR UPDATE",
                connection,
                transaction
            );
            hold.Parameters.Add(new() { Value = held.Id() });
            await hold.ExecuteNonQueryAsync();
            await RunAsync();
            await FrappeApp.WaitUntilAsync(
                async () => await ClosedAsync(one) > 0 && await ClosedAsync(two) > 0,
                "the ones nobody holds"
            );
            await Assert.That(await ClosedAsync(one)).IsEqualTo(1);
        }

        await RunAsync();
        await FrappeApp.WaitUntilAsync(async () => await ClosedAsync(one) > 1, "the one that was held");
    }

    /// <summary>Each run is of a later tick: one that is not newer than the last one is skipped.</summary>
    private async Task RunAsync() =>
        await Assert
            .That(
                await app.Launcher.RunAsync(
                    "branches.settle_branches",
                    Start.AddMinutes(Interlocked.Increment(ref ticks)),
                    CancellationToken.None
                )
            )
            .IsEqualTo(JobOutcome.Completed);

    private Task LastDayAsync(Guid branch, int days) =>
        app.ExecuteAsOwnerAsync(
            $"UPDATE branches.branches SET last_day = current_date + ({days}), closing_reason = 'sold' WHERE id = '{branch}'"
        );

    private Task<long> ClosedAsync(TenantId business) =>
        app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM branches.outbox_messages WHERE tenant_id = '{business}' AND subject LIKE '%branch.closed%'"
        );
}
