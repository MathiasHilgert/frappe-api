using Frappe.Platform.Domain;
using Frappe.Platform.Persistence;
using Frappe.Platform.Persistence.Migrations;
using Frappe.Widgets.Domain.Ledger;
using Frappe.Widgets.Domain.Materials;
using Frappe.Widgets.Domain.Technicians;
using Frappe.Widgets.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>Tables of no business: everyone reads them, and the database decides who writes them.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
[NotInParallel(nameof(MigratorTests))]
public sealed class GlobalTableTests(WidgetsApp app)
{
    private const string Codes = "SELECT string_agg(id, ',' ORDER BY id) FROM widgets.materials WHERE NOT is_retired";

    private static readonly Locale Speaks = Locale.Create("en").Value;

    [Test]
    public async Task GlobalTable_IsReadTheSame_ByEveryTenantAndByNone()
    {
        var tenant = await app.NewTenantAsync();

        await Assert.That(await app.ScalarAsRuntimeAsync<string>(tenant, Codes)).IsEqualTo("glass,oak,steel");
        await Assert.That(await app.ScalarAsRuntimeAsync<string>(tenant: null, Codes)).IsEqualTo("glass,oak,steel");
    }

    [Test]
    [Arguments("INSERT INTO widgets.materials (id, name, is_retired) VALUES ('lead', '[]', false) RETURNING id")]
    [Arguments("UPDATE widgets.materials SET is_retired = true RETURNING id")]
    [Arguments("DELETE FROM widgets.materials RETURNING id")]
    public async Task ReadOnlyGlobalTable_IsNeverWrittenByTheApplication(string write)
    {
        var act = async () => await app.ScalarAsRuntimeAsync<string>(tenant: null, write);

        var exception = await Assert.That(act).Throws<PostgresException>();
        await Assert.That(exception!.SqlState).IsEqualTo(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Test]
    public async Task WritableGlobalTable_IsWrittenWithoutATenant()
    {
        const string write = """
            INSERT INTO widgets.material_prices
              (id, per_kilo, version, created_at, created_by, modified_at, modified_by)
            VALUES ('written', 3.50, 1, now(), 'x', now(), 'x')
            ON CONFLICT (id) DO UPDATE SET per_kilo = excluded.per_kilo RETURNING per_kilo
            """;

        await Assert.That(await app.ScalarAsRuntimeAsync<decimal>(tenant: null, write)).IsEqualTo(3.50m);
    }

    [Test]
    public async Task ReadOnlyGlobalTable_ThatHadMoreRights_LosesThem_WhenTheMigratorRuns()
    {
        await app.ExecuteAsOwnerAsync(
            $"GRANT ALL ON widgets.materials TO {FrappeApp.RuntimeRole}; GRANT ALL ON widgets.materials TO PUBLIC"
        );

        await app.MigrateAsync(FrappeApp.RuntimeRole);

        var rights = await app.ScalarAsOwnerAsync<string>(
            $"""
            SELECT string_agg(privilege_type, ',' ORDER BY privilege_type) FROM information_schema.role_table_grants
            WHERE table_schema = 'widgets' AND table_name = 'materials' AND grantee = '{FrappeApp.RuntimeRole}'
            """
        );
        var everyone = await app.ScalarAsOwnerAsync<long>(
            """
            SELECT count(*) FROM information_schema.role_table_grants
            WHERE table_schema = 'widgets' AND table_name = 'materials' AND grantee = 'PUBLIC'
            """
        );
        await Assert.That(rights).IsEqualTo("SELECT");
        await Assert.That(everyone).IsEqualTo(0);
    }

    [Test]
    public async Task ReadOnlyGlobalTable_WrittenThroughAnotherRole_StopsTheMigrator()
    {
        await app.ExecuteAsOwnerAsync(
            $"""
            CREATE ROLE catalogue_writers;
            GRANT INSERT ON widgets.materials TO catalogue_writers;
            GRANT catalogue_writers TO {FrappeApp.RuntimeRole}
            """
        );
        try
        {
            var act = async () => await app.MigrateAsync(FrappeApp.RuntimeRole);

            var exception = await Assert.That(act).Throws<PolicyCoverageException>();
            await Assert.That(exception!.Message).Contains("materials");
        }
        finally
        {
            await app.ExecuteAsOwnerAsync("DROP OWNED BY catalogue_writers; DROP ROLE catalogue_writers");
        }
    }

    [Test]
    public async Task ReferenceDataThatChangesATenantsRow_StopsTheMigrator()
    {
        var act = async () => await LoadAsync<TouchesALedger>();

        var exception = await Assert.That(act).Throws<InvalidOperationException>();
        await Assert.That(exception!.Message).Contains(nameof(LedgerEntry));
    }

    [Test]
    public async Task ReferenceDataThatAddsAPrivateRow_StopsTheMigrator()
    {
        var act = async () => await LoadAsync<ShippedTechnician>();

        var exception = await Assert.That(act).Throws<InvalidOperationException>();
        await Assert.That(exception!.Message).Contains(nameof(Technician)).And.Contains("private");
    }

    [Test]
    public async Task GlobalRow_IsSavedByTheApplication_WithoutATenant()
    {
        var code = $"saved-{Guid.NewGuid():N}";
        var client = app.WidgetsClientFor(await app.NewTenantAsync());

        var outcome = await client.ChangeAsync(
            (services, _) =>
            {
                services.GetRequiredService<WidgetsDbContext>().MaterialPrices.Add(MaterialPrice.Quote(new(code), 2));
                return ValueTask.FromResult(Result.Success);
            }
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert
            .That(
                await app.ScalarAsRuntimeAsync<decimal>(
                    tenant: null,
                    $"SELECT per_kilo FROM widgets.material_prices WHERE id = '{code}'"
                )
            )
            .IsEqualTo(2m);
    }

    [Test]
    public async Task GlobalRow_WrittenOnAUsersRequest_DoesNotSayWhoWroteIt()
    {
        var code = $"written-{Guid.NewGuid():N}";
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        var widget = await client.AssembleAsync();

        var saved = await client.ChangeAsync(
            (services, _) =>
            {
                services.GetRequiredService<WidgetsDbContext>().MaterialPrices.Add(MaterialPrice.Quote(new(code), 2));
                return ValueTask.FromResult(Result.Success);
            }
        );
        var changed = await client.ChangeAsync(
            async (services, token) =>
            {
                var prices = services.GetRequiredService<WidgetsDbContext>().MaterialPrices;
                (await prices.SingleAsync(price => price.Id == new MaterialCode(code), token)).Reprice(3);
                return Result.Success;
            }
        );

        await Assert.That(saved.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert.That(changed.Status).IsEqualTo(TriggerStatus.Succeeded);
        var writers = await app.ScalarAsOwnerAsync<string>(
            $"SELECT created_by || ',' || modified_by || ',' || version FROM widgets.material_prices WHERE id = '{code}'"
        );
        await Assert.That(writers).IsEqualTo("user,user,2");
        // The audit keeps who it was, with the business the person was working in.
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<string>(
                    $"""
                    SELECT string_agg(target.change || ':' || entry.actor_id || ':' || target.type, ',' ORDER BY target.change DESC)
                    FROM platform.audit_targets AS target JOIN platform.audit_entries AS entry ON entry.id = target.entry_id
                    WHERE target.id = '{code}' AND entry.tenant_id = '{client.Principal.TenantId}'
                    """
                )
            )
            .IsEqualTo("created:user-1:widgets.material_price,changed:user-1:widgets.material_price");
        // The row of a business still says who: only the people of that business read it.
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<string>(
                    $"SELECT created_by FROM widgets.widgets WHERE id = '{widget.Value}'"
                )
            )
            .IsEqualTo(client.Principal.SubjectId);
    }

    [Test]
    public async Task GlobalRow_WrittenByThePlatform_NamesNoPerson()
    {
        var code = $"sys-{Guid.NewGuid():N}";

        var outcome = await app.SystemInNoTenant()
            .ChangeAsync(
                (services, _) =>
                {
                    services
                        .GetRequiredService<WidgetsDbContext>()
                        .MaterialPrices.Add(MaterialPrice.Quote(new(code), 2));
                    return ValueTask.FromResult(Result.Success);
                }
            );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<string>(
                    $"SELECT concat(entry.actor_type, ':', entry.actor_id, ':', entry.actor_name) FROM platform.audit_targets AS target JOIN platform.audit_entries AS entry ON entry.id = target.entry_id WHERE target.id = '{code}'"
                )
            )
            .IsEqualTo("system::");
    }

    [Test]
    public async Task GlobalRow_DeletedByAPersonInNoBusiness_IsRecordedWithNoBusiness()
    {
        var code = $"gone-{Guid.NewGuid():N}";
        var person = app.UserInNoTenant(WidgetsClient.Permissions);
        var created = await person.ChangeAsync(
            (services, _) =>
            {
                services.GetRequiredService<WidgetsDbContext>().MaterialPrices.Add(MaterialPrice.Quote(new(code), 2));
                return ValueTask.FromResult(Result.Success);
            }
        );

        var deleted = await person.ChangeAsync(
            async (services, token) =>
            {
                var prices = services.GetRequiredService<WidgetsDbContext>().MaterialPrices;
                prices.Remove(await prices.SingleAsync(price => price.Id == new MaterialCode(code), token));
                return Result.Success;
            }
        );

        await Assert.That(created.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert.That(deleted.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<string>(
                    $"""
                    SELECT string_agg(target.change || ':' || entry.actor_id || ':' || coalesce(entry.tenant_id::text, 'none'), ',' ORDER BY target.change)
                    FROM platform.audit_targets AS target JOIN platform.audit_entries AS entry ON entry.id = target.entry_id
                    WHERE target.id = '{code}'
                    """
                )
            )
            .IsEqualTo("created:user-1:none,deleted:user-1:none");
    }

    [Test]
    public async Task Deletion_OfAnAggregateAtAnotherVersion_IsRefused_AndDeletesNothing()
    {
        var code = $"moved-{Guid.NewGuid():N}";
        var person = app.UserInNoTenant(WidgetsClient.Permissions);
        await person.ChangeAsync(
            (services, _) =>
            {
                services.GetRequiredService<WidgetsDbContext>().MaterialPrices.Add(MaterialPrice.Quote(new(code), 2));
                return ValueTask.FromResult(Result.Success);
            }
        );

        var stale = await DeleteAsync(person.AtVersion(7));
        var left = await CountAsync();
        var current = await DeleteAsync(person.AtVersion(1));

        await Assert.That(stale.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(stale.Error!.Code).IsEqualTo(PlatformErrors.VersionMismatchCode);
        await Assert.That(left).IsEqualTo(1);
        await Assert.That(current.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert.That(await CountAsync()).IsEqualTo(0);

        ValueTask<TriggerOutcome<Result>> DeleteAsync(FrappeClient client) =>
            client.ChangeAsync(
                async (services, token) =>
                {
                    var prices = services.GetRequiredService<WidgetsDbContext>().MaterialPrices;
                    prices.Remove(await prices.SingleAsync(price => price.Id == new MaterialCode(code), token));
                    return Result.Success;
                }
            );

        Task<long> CountAsync() =>
            app.ScalarAsOwnerAsync<long>($"SELECT count(*) FROM widgets.material_prices WHERE id = '{code}'");
    }

    [Test]
    public async Task ChangeOfAGlobalRow_ThatFails_LeavesNoRecord()
    {
        var code = $"undone-{Guid.NewGuid():N}";
        var client = app.WidgetsClientFor(await app.NewTenantAsync());

        var outcome = await client.ChangeAsync(
            (services, _) =>
            {
                services.GetRequiredService<WidgetsDbContext>().MaterialPrices.Add(MaterialPrice.Quote(new(code), 2));
                return ValueTask.FromResult<Result>(Error.Conflict("widgets.sample.refused", "Refused."));
            }
        );

        await Assert.That(outcome.Status).IsNotEqualTo(TriggerStatus.Succeeded);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<long>($"SELECT count(*) FROM platform.audit_targets WHERE id = '{code}'")
            )
            .IsEqualTo(0);
    }

    [Test]
    public async Task WhoWroteAGlobalRow_ReadThroughAnotherRole_StopsTheMigrator()
    {
        await app.ExecuteAsOwnerAsync(
            $"""
            CREATE ROLE record_readers;
            GRANT SELECT ON platform.global_changes TO record_readers;
            GRANT record_readers TO {FrappeApp.RuntimeRole}
            """
        );
        try
        {
            var act = async () => await app.MigrateAsync(FrappeApp.RuntimeRole);

            var exception = await Assert.That(act).Throws<PolicyCoverageException>();
            await Assert.That(exception!.Message).Contains("global_changes");
        }
        finally
        {
            await app.ExecuteAsOwnerAsync("DROP OWNED BY record_readers; DROP ROLE record_readers");
        }
    }

    [Test]
    public async Task WhoWroteAGlobalRow_ThatHadMoreRights_LosesThem_WhenTheMigratorRuns()
    {
        await app.ExecuteAsOwnerAsync(
            $"GRANT ALL ON platform.global_changes TO {FrappeApp.RuntimeRole}; GRANT ALL ON platform.global_changes TO PUBLIC"
        );

        await app.MigrateAsync(FrappeApp.RuntimeRole);

        var rights = await app.ScalarAsOwnerAsync<string>(
            $"""
            SELECT string_agg(privilege_type, ',' ORDER BY privilege_type) FROM information_schema.role_table_grants
            WHERE table_schema = 'platform' AND table_name = 'global_changes'
              AND grantee IN ('{FrappeApp.RuntimeRole}', 'PUBLIC')
            """
        );
        await Assert.That(rights).IsEqualTo("INSERT");
    }

    [Test]
    [Arguments("SELECT count(*) FROM platform.global_changes")]
    [Arguments("UPDATE platform.global_changes SET subject = 'nobody' RETURNING 1")]
    [Arguments("DELETE FROM platform.global_changes RETURNING 1")]
    public async Task WhoWroteAGlobalRow_IsNeitherReadNorChangedByTheApplication(string statement)
    {
        var act = async () => await app.ScalarAsRuntimeAsync<long>(await app.NewTenantAsync(), statement);

        var exception = await Assert.That(act).Throws<PostgresException>();
        await Assert.That(exception!.SqlState).IsEqualTo(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Test]
    public async Task GlobalTable_ThatKeptRowLevelSecurity_StopsTheMigrator()
    {
        await app.ExecuteAsOwnerAsync("ALTER TABLE widgets.material_prices ENABLE ROW LEVEL SECURITY");
        try
        {
            var act = async () => await app.MigrateAsync(FrappeApp.RuntimeRole);

            var exception = await Assert.That(act).Throws<PolicyCoverageException>();
            await Assert.That(exception!.Message).Contains("material_prices");
        }
        finally
        {
            await app.ExecuteAsOwnerAsync("ALTER TABLE widgets.material_prices DISABLE ROW LEVEL SECURITY");
        }
    }

    [Test]
    public async Task ReferenceData_IsBroughtBackToItsFile_AndWhatLeftItIsRetired()
    {
        await app.ExecuteAsOwnerAsync(
            """
            DELETE FROM widgets.materials WHERE id = 'oak';
            UPDATE widgets.materials SET is_retired = true WHERE id = 'glass';
            UPDATE widgets.materials SET name = '{"en": "Wrong"}' WHERE id = 'steel';
            INSERT INTO widgets.materials (id, name, is_retired) VALUES ('asbestos', '{"en": "Asbestos"}', false)
            """
        );

        await app.MigrateAsync(FrappeApp.RuntimeRole);

        var steel = await app.ScalarAsOwnerAsync<string>(
            "SELECT name ->> 'es' FROM widgets.materials WHERE id = 'steel'"
        );
        var asbestos = await app.ScalarAsOwnerAsync<bool>(
            "SELECT is_retired FROM widgets.materials WHERE id = 'asbestos'"
        );
        await Assert.That(await app.ScalarAsOwnerAsync<string>(Codes)).IsEqualTo("glass,oak,steel");
        await Assert.That(steel).IsEqualTo("Acero");
        await Assert.That(asbestos).IsTrue();
    }

    [Test]
    public async Task ReferenceDataThatFails_LeavesNothingBehind_AndStopsTheMigrator()
    {
        var act = async () => await LoadAsync<BrokenFile>();

        await Assert.That(act).Throws<InvalidDataException>();
        await Assert
            .That(await app.ScalarAsOwnerAsync<long>("SELECT count(*) FROM widgets.materials WHERE id = 'half'"))
            .IsEqualTo(0);
    }

    [Test]
    public async Task ReferenceData_IsSavedAsTheSystem()
    {
        await LoadAsync<FirstPrice>();

        var author = await app.ScalarAsOwnerAsync<string>(
            "SELECT created_by FROM widgets.material_prices WHERE id = 'first'"
        );
        await Assert.That(author).IsEqualTo("system");
    }

    [Test]
    public async Task ReferenceDataThatRaisesAnEvent_IsRefused_BecauseNobodyWouldPublishIt()
    {
        var act = async () => await LoadAsync<WidgetOfNobody>();

        var exception = await Assert.That(act).Throws<InvalidOperationException>();
        await Assert.That(exception!.Message).Contains("WidgetAssembled");
    }

    private Task LoadAsync<TData>()
        where TData : class, IReferenceData<WidgetsDbContext> =>
        app.MigrateAsync(FrappeApp.RuntimeRole, services =>
            services.AddScoped<IReferenceData<WidgetsDbContext>, TData>()
        );

    private sealed class BrokenFile : IReferenceData<WidgetsDbContext>
    {
        public async Task LoadAsync(WidgetsDbContext context, CancellationToken cancellationToken)
        {
#pragma warning disable RS0030 // What the loader of a module could do, and the Migrator undoes.
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO widgets.materials (id, name, is_retired) VALUES ('half', '{{}}', false)",
                cancellationToken
            );
#pragma warning restore RS0030
            throw new InvalidDataException("The file is broken.");
        }
    }

    private sealed class FirstPrice : IReferenceData<WidgetsDbContext>
    {
        public Task LoadAsync(WidgetsDbContext context, CancellationToken cancellationToken)
        {
            context.MaterialPrices.Add(MaterialPrice.Quote(new("first"), 1));
            return Task.CompletedTask;
        }
    }

    private sealed class TouchesALedger : IReferenceData<WidgetsDbContext>
    {
        public Task LoadAsync(WidgetsDbContext context, CancellationToken cancellationToken)
        {
            var entry = LedgerEntry.Record(
                new WidgetId(Guid.NewGuid()),
                LedgerKind.Assembled,
                DateTimeOffset.UnixEpoch
            );
            context.Ledger.Attach(entry).State = EntityState.Modified;
            return Task.CompletedTask;
        }
    }

    private sealed class ShippedTechnician : IReferenceData<WidgetsDbContext>
    {
        public Task LoadAsync(WidgetsDbContext context, CancellationToken cancellationToken)
        {
            context.Technicians.Add(
                Technician.Enroll(TechnicianId.New(), ContactEmail.Create("shipped@example.com").Value, Speaks)
            );
            return Task.CompletedTask;
        }
    }

    private sealed class WidgetOfNobody : IReferenceData<WidgetsDbContext>
    {
        public Task LoadAsync(WidgetsDbContext context, CancellationToken cancellationToken)
        {
            var part = new WidgetPartDraft(WidgetName.Create("Bolt").Value, Quantity.Create(1).Value);
            context.Widgets.Add(
                Widget.Assemble(WidgetName.Create("Nobody's").Value, [part], DateTimeOffset.UnixEpoch).Value
            );
            return Task.CompletedTask;
        }
    }
}
