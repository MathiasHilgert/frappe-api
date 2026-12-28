using Frappe.Platform.Domain;
using Frappe.Platform.Scheduling;
using Frappe.Widgets.Domain.Technicians;
using Npgsql;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>After a rotation the old values move to the new key on their own, and nothing else about them changes.</summary>
[ClassDataSource<RetentionApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(JobsApp.Key)]
public sealed class KeyRotationTests(RetentionApp app)
{
    private const string Job = "platform.reencrypt_personal_data";
    private const string Address = "ada@example.com";

    private static readonly Locale Speaks = Locale.Create("en").Value;

    private static readonly DateTimeOffset Tick = new(2026, 12, 16, 3, 30, 0, TimeSpan.Zero);

    [Test]
    public async Task ValuesOfARetiredKey_AreProtectedWithTheCurrentOne_InEveryTenant_AlsoAClosedOne()
    {
        var first = await ArrangeAsync();
        var second = await ArrangeAsync(isActive: false);

        var outcome = await app.Launcher.RunAsync(Job, Tick, CancellationToken.None);

        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        foreach (var (tenant, id) in new[] { first, second })
        {
            await Assert.That(await ReadAsync(tenant, id, "contact")).StartsWith("k1:");
            await Assert.That(await ReadAsync(tenant, id, "version::text || modified_by")).IsEqualTo("2user-1");

            string? loaded = null;
            await app.WidgetsClientFor(tenant)
                .ChangeWidgetAsync(id, widget =>
                {
                    loaded = widget.Contact?.Value;
                    return Result.Success;
                });
            await Assert.That(loaded).IsEqualTo(Address);
        }
    }

    [Test]
    public async Task ValueOfNoTenant_IsProtectedWithTheCurrentKeyToo()
    {
        var technician = Technician.Enroll(
            TechnicianId.New(),
            ContactEmail.Create($"{Guid.NewGuid():N}@example.com").Value,
            Speaks
        );
        await app.SystemInNoTenant()
            .ChangeAsync(
                (services, _) =>
                {
                    services.GetRequiredService<ITechnicianRepository>().Add(technician);
                    return ValueTask.FromResult(Result.Success);
                }
            );
        var id = technician.Id.Value;
        var retired = app.ProtectWithKey(
            RetentionApp.RetiredKey,
            tenant: null,
            "widgets.technicians",
            "email",
            id,
            technician.Email!.Value
        );
        await app.ExecuteAsOwnerAsync($"UPDATE widgets.technicians SET email = '{retired}' WHERE id = '{id:D}'");

        var outcome = await app.Launcher.RunAsync(Job, Tick.AddDays(2), CancellationToken.None);

        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<string>(
                    $"SELECT split_part(email, ':', 1) || ',' || version FROM widgets.technicians WHERE id = '{id:D}'"
                )
            )
            .IsEqualTo("k1,1");
    }

    [Test]
    public async Task ValueOfARowSomebodyIsChanging_IsWaitedFor_AndNotLeftBehind()
    {
        var (tenant, id) = await ArrangeAsync();
        await using var connection = new NpgsqlConnection(app.OwnerConnectionString);
        await connection.OpenAsync();
        await using var transaction = await HoldAsync(connection, id);

        var running = app.Launcher.RunAsync(Job, Tick.AddDays(3), CancellationToken.None);
        await FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM pg_stat_activity WHERE {connection.ProcessID} = ANY(pg_blocking_pids(pid))"
                ) > 0,
            "the job waits for the row"
        );
        await transaction.CommitAsync();

        await Assert.That(await running).IsEqualTo(JobOutcome.Completed);
        await Assert.That(await ReadAsync(tenant, id, "contact")).StartsWith("k1:");
    }

    [Test]
    public async Task ValueOfARowHeldForLong_FailsTheRun_AndStopsNothingElse()
    {
        var held = await ArrangeAsync();
        await using var connection = new NpgsqlConnection(app.OwnerConnectionString);
        await connection.OpenAsync();
        await using var transaction = await HoldAsync(connection, held.Id);
        var free = await ArrangeAsync();

        var outcome = await app.Launcher.RunAsync(Job, Tick.AddDays(4), CancellationToken.None);
        await transaction.CommitAsync();
        var next = await app.Launcher.RunAsync(Job, Tick.AddDays(5), CancellationToken.None);

        await Assert.That(outcome).IsEqualTo(JobOutcome.Failed);
        await Assert.That(await ReadAsync(free.Tenant, free.Id, "contact")).StartsWith("k1:");
        await Assert.That(next).IsEqualTo(JobOutcome.Completed);
        await Assert.That(await ReadAsync(held.Tenant, held.Id, "contact")).StartsWith("k1:");
    }

    [Test]
    public async Task ValueNoKeyCanRead_IsLeftAlone_FailsTheRun_AndStopsNothingElse()
    {
        var broken = await ArrangeAsync();
        await StoreAsync(broken.Id, "k0:bm90IGEgY2lwaGVydGV4dA==");
        var healthy = await ArrangeAsync();

        var outcome = await app.Launcher.RunAsync(Job, Tick.AddDays(1), CancellationToken.None);

        await Assert.That(outcome).IsEqualTo(JobOutcome.Failed);
        await Assert.That(await ReadAsync(broken.Tenant, broken.Id, "contact")).StartsWith("k0:");
        await Assert.That(await ReadAsync(healthy.Tenant, healthy.Id, "contact")).StartsWith("k1:");
        await app.ExecuteAsOwnerAsync($"DELETE FROM widgets.widgets WHERE id = '{broken.Id.Value:D}'");
    }

    private static async Task<NpgsqlTransaction> HoldAsync(NpgsqlConnection connection, WidgetId id)
    {
        var transaction = await connection.BeginTransactionAsync();
        await using var hold = new NpgsqlCommand(
            "SELECT 1 FROM widgets.widgets WHERE id = $1 FOR UPDATE",
            connection,
            transaction
        );
        hold.Parameters.Add(new() { Value = id.Value });
        await hold.ExecuteNonQueryAsync();
        return transaction;
    }

    private async Task<(TenantId Tenant, WidgetId Id)> ArrangeAsync(bool isActive = true)
    {
        var tenant = await app.NewTenantAsync(isActive);
        var client = app.WidgetsClientFor(tenant);
        var id = await client.AssembleAsync();
        await client.ChangeWidgetAsync(id, widget => widget.AssignContact(ContactEmail.Create(Address).Value));
        await StoreAsync(
            id,
            app.ProtectWithKey(RetentionApp.RetiredKey, tenant, "widgets.widgets", "contact", id.Value, Address)
        );
        return (tenant, id);
    }

    private Task StoreAsync(WidgetId id, string contact) =>
        app.ExecuteAsOwnerAsync($"UPDATE widgets.widgets SET contact = '{contact}' WHERE id = '{id.Value:D}'");

    private Task<string?> ReadAsync(TenantId tenant, WidgetId id, string column) =>
        app.ScalarAsRuntimeAsync<string>(tenant, $"SELECT {column} FROM widgets.widgets WHERE id = '{id.Value:D}'");
}
