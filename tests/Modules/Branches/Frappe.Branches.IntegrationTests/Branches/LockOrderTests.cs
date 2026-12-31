using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.Json;
using Frappe.Branches.Application.Attention.LookAtBranches;
using Frappe.Branches.Application.Branches.SettleBranches;
using Frappe.Branches.IntegrationTests.Holidays;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;
using Npgsql;

namespace Frappe.Branches.IntegrationTests.Branches;

/// <summary>Two who change the same branch at once take turns: neither holds what the other waits for.</summary>
[ClassDataSource<HolidaysApp>(Shared = SharedType.PerClass)]
[NotInParallel(nameof(LockOrderTests))]
public sealed class LockOrderTests(HolidaysApp app)
{
    private static readonly DateOnly LabourDay = new(TimeProvider.System.GetUtcNow().Year + 1, 5, 1);

    private static object Gorriti { get; } = new
    {
        locality = BranchSteps.BuenosAires,
        street = "Gorriti",
        number = "4900",
        foundBy = "byHand",
    };

    /// <summary>
    /// The answer holds the schedule of a branch and names the branch in what it writes; whoever moves or deletes it
    /// holds the branch and waits for its schedule.
    /// </summary>
    [Test]
    [Arguments("relocation")]
    [Arguments("deletion")]
    public async Task Answer_WhileItsBranchIsMovedOrDeleted_IsNotInACircle(string act)
    {
        using var client = app.ProvenOwner(await app.NewTenantAsync());
        var (first, last) = InOrder(await client.NewAsync("Uno"), await client.NewAsync("Dos"));
        if (act is "relocation")
        {
            // Only one that worked moves, and only one that never did is deleted.
            using var launched = await client.ActAsync(HttpMethod.Post, await client.ReadyAsync(first), "launch");
            launched.EnsureSuccessStatusCode();
            first = await client.JsonAsync($"branches/{first.Id()}");
        }

        await using Gate gate = new(app.OwnerConnectionString);
        await gate.HoldAsync("SELECT 1 FROM branches.schedules WHERE id = $1 FOR UPDATE", last.Id());
        var answering = AnswerAsync();
        await WaitingAsync(1, "0 seconds");
        var acting = ActAsync();

        // Longer than PostgreSQL takes to look for a circle: whoever finds one from here on is the answer, which nobody
        // repeats.
        await WaitingAsync(2, "1.5 seconds");
        await gate.ReleaseAsync();

        await Assert.That(await answering).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await acting).IsEqualTo(HttpStatusCode.NoContent);

        async Task<HttpStatusCode> AnswerAsync()
        {
            using var answered = await client.LoadAsync(
                "branch-holiday-answers",
                new
                {
                    calendar = "AR",
                    key = "labour-day",
                    date = LabourDay,
                    branchIds = new[] { first.Id(), last.Id() },
                    answer = "closed",
                }
            );
            return answered.StatusCode;
        }

        async Task<HttpStatusCode> ActAsync()
        {
            using var acted = act is "deletion"
                ? await client.ActAsync(HttpMethod.Delete, first, path: null)
                : await client.ActAsync(HttpMethod.Post, first, act, Gorriti);
            return acted.StatusCode;
        }
    }

    /// <summary>
    /// The hourly job holds a branch whose last day came, and a business that changed is about to write what that
    /// branch needs.
    /// </summary>
    [Test]
    public async Task WhatABranchNeeds_LookedAtTwiceAtOnce_IsWrittenOnce()
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var (_, last) = InOrder(await client.WorkingAsync("Uno"), await client.WorkingAsync("Dos"));
        var ending = await client.WorkingAsync("Termina hoy");
        app.Businesses.Say(
            business,
            KnownBusinesses.Usual with
            {
                Contact = new(null, null, null, null, null, null, null, null),
            }
        );
        var now = TimeProvider.System.GetUtcNow();
        await SettleAsync(now);
        await app.ExecuteAsOwnerAsync(
            $"""
            DELETE FROM branches.branch_attention WHERE id = '{ending.Id()}';
            UPDATE branches.branches SET last_day = '{ending.Today():yyyy-MM-dd}', closing_reason = 'sold'
                WHERE id = '{ending.Id()}';
            """
        );

        await using Gate gate = new(app.OwnerConnectionString);
        await gate.HoldAsync("SELECT 1 FROM branches.branch_attention WHERE id = $1 FOR UPDATE", last.Id());
        var looking = app.SystemFor(business).SendAsync<LookAtBranches, Result>(new());
        await WaitingAsync(1, "0 seconds");
        var settling = SettleAsync(now.AddMinutes(1));
        await WaitingAsync(2, "1.5 seconds");
        await gate.ReleaseAsync();
        var looked = await looking;
        await settling;

        await Assert.That((looked.Error?.Code, looked.Value?.IsSuccess)).IsEqualTo((null, true));
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM branches.branch_attention WHERE tenant_id = '{business}'"
                )
            )
            .IsEqualTo(3);

        async Task SettleAsync(DateTimeOffset at)
        {
            var settled = await app.SystemFor(business).SendAsync<SettleBranches, Result>(new(at));
            await Assert.That((settled.Error?.Code, settled.Value?.IsSuccess)).IsEqualTo((null, true));
        }
    }

    /// <summary>
    /// Whoever takes a name writes down every branch that ended, so two who do it at once meet at the same rows: the second
    /// waits for the first, and is not told that the name is taken.
    /// </summary>
    [Test]
    [Arguments("renamed")]
    [Arguments("reopened")]
    [Arguments("created")]
    public async Task NameOfABranchThatEnded_IsWaitedFor_WhileSomebodyHoldsIt(string act)
    {
        var business = await app.NewTenantAsync();
        using var client = app.Owner(business);
        var ended = await client.WorkingAsync("Palermo");
        var other = await client.NewAsync("Otra");
        await app.ExecuteAsOwnerAsync(
            $"UPDATE branches.branches SET last_day = current_date - 3, closing_reason = 'sold' WHERE id = '{ended.Id()}'"
        );
        if (act is "reopened")
            await app.CloseForGoodAsync(other.Id());

        var read = await client.JsonAsync($"branches/{other.Id()}");
        await using Gate gate = new(app.OwnerConnectionString);
        await gate.HoldAsync("SELECT 1 FROM branches.branches WHERE id = $1 FOR NO KEY UPDATE", ended.Id());
        var taking = TakeAsync();
        await WaitingAsync(1, "0 seconds");
        await gate.ReleaseAsync();

        await Assert.That((int)await taking).IsBetween(200, 204);

        async Task<HttpStatusCode> TakeAsync()
        {
            using var taken = act switch
            {
                "renamed" => await client.EditAsync(read, new { name = "Palermo" }),
                "reopened" => await client.ActAsync(HttpMethod.Post, read, "reopening", new { name = "Palermo" }),
                _ => await client.CreateAsync("Palermo"),
            };
            return taken.StatusCode;
        }
    }

    /// <summary>Several are held in the order of their ids.</summary>
    private static (JsonElement First, JsonElement Last) InOrder(JsonElement one, JsonElement other) =>
        one.Id().CompareTo(other.Id()) < 0 ? (one, other) : (other, one);

    /// <summary>Until so many wait for somebody, for at least that time.</summary>
    private Task WaitingAsync(int count, string time) =>
        FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"""
                    SELECT count(*) FROM pg_stat_activity
                    WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE '%branches.%'
                        AND clock_timestamp() - query_start >= interval '{time}'
                    """
                ) >= count,
            "the ones that wait"
        );

    /// <summary>A row that somebody else holds, until it is released.</summary>
    private sealed class Gate(string connectionString) : IAsyncDisposable
    {
        private readonly NpgsqlConnection _connection = new(connectionString);
        private NpgsqlTransaction? _transaction;

        public async Task HoldAsync([ConstantExpected] string row, Guid id)
        {
            await _connection.OpenAsync();
            _transaction = await _connection.BeginTransactionAsync();
#pragma warning disable CA2100 // Every caller writes the statement as a constant.
            await using NpgsqlCommand hold = new(row, _connection, _transaction);
#pragma warning restore CA2100
            hold.Parameters.Add(new() { Value = id });
            await hold.ExecuteNonQueryAsync();
        }

        public Task ReleaseAsync() => _transaction!.CommitAsync();

        public ValueTask DisposeAsync() => _connection.DisposeAsync();
    }
}
