using Frappe.Platform.Domain;
using Frappe.Widgets.Domain.Technicians;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>People who belong to no business: stored with no tenant, encrypted, and found the same from anywhere.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class PrivateTableTests(WidgetsApp app)
{
    private static readonly Locale Speaks = Locale.Create("en").Value;

    [Test]
    public async Task Person_IsStoredEncrypted_AndLoadsBack_WithNoTenant()
    {
        var email = NewEmail();
        var person = app.UserInNoTenant(WidgetsClient.Permissions);

        var id = await EnrollAsync(person, email);

        var stored = await app.ScalarAsRuntimeAsync<string>(
            tenant: null,
            $"SELECT email FROM widgets.technicians WHERE id = '{id.Value:D}'"
        );
        await Assert.That(stored).StartsWith("k1:");
        await Assert.That(await FindAsync(person, email)).IsEqualTo((id, email));
    }

    [Test]
    public async Task Person_IsFoundTheSame_WhicheverBusinessTheWorkRunsIn()
    {
        var email = NewEmail();
        var business = app.WidgetsClientFor(await app.NewTenantAsync());
        var other = app.WidgetsClientFor(await app.NewTenantAsync());

        var id = await EnrollAsync(business, email);

        await Assert.That(await FindAsync(other, email)).IsEqualTo((id, email));
        await Assert.That(await FindAsync(app.SystemInNoTenant(), email)).IsEqualTo((id, email));
    }

    [Test]
    public async Task SameUniqueValue_IsRefused_FromAnyBusiness()
    {
        var email = NewEmail();
        await EnrollAsync(app.WidgetsClientFor(await app.NewTenantAsync()), email);

        var again = await AddAsync(
            app.WidgetsClientFor(await app.NewTenantAsync()),
            Technician.Enroll(TechnicianId.New(), email, Speaks)
        );

        await Assert.That(again.Error?.Code).IsEqualTo(TechnicianErrors.EmailTakenCode);
    }

    [Test]
    public async Task WhatAPersonOwns_IsStoredEncrypted_AndIsUniqueToo()
    {
        var person = app.UserInNoTenant(WidgetsClient.Permissions);
        var backup = NewEmail();
        var email = NewEmail();
        var technician = Technician.Enroll(TechnicianId.New(), email, Speaks);
        technician.NameBackup(backup);
        var rival = Technician.Enroll(TechnicianId.New(), NewEmail(), Speaks);
        rival.NameBackup(backup);

        var saved = await AddAsync(person, technician);
        var refused = await AddAsync(person, rival);

        await Assert.That(saved.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert.That(refused.Error?.Code).IsEqualTo(TechnicianErrors.BackupTakenCode);
        await Assert
            .That(
                await app.ScalarAsOwnerAsync<string>(
                    $"SELECT split_part(email, ':', 1) FROM widgets.technician_backups WHERE id = '{technician.Id.Value:D}'"
                )
            )
            .IsEqualTo("k1");
        ContactEmail? loaded = null;
        await person.ReadAsync(
            async (services, token) =>
            {
                var technicians = services.GetRequiredService<ITechnicianRepository>();
                loaded = (await technicians.FindByEmailAsync(email, token))?.Backup?.Email;
                return Result.Success;
            }
        );
        await Assert.That(loaded).IsEqualTo(backup);
    }

    [Test]
    public async Task HashOfAPrivateValue_IsNotTheOneAnyTenantKeeps()
    {
        var client = app.WidgetsClientFor(await app.NewTenantAsync());
        var email = NewEmail();
        var id = await EnrollAsync(client, email);
        var widget = await client.AssembleAsync();
        await client.ChangeWidgetAsync(widget, one => one.AssignContact(email));

        var isShared = await app.ScalarAsOwnerAsync<bool>(
            $"""
            SELECT (SELECT email_lookup FROM widgets.technicians WHERE id = '{id.Value:D}')
                 = (SELECT contact_lookup FROM widgets.widgets WHERE id = '{widget.Value:D}')
            """
        );

        await Assert.That(isShared).IsFalse();
    }

    [Test]
    public async Task PrivateRow_SaysWhoWroteIt_AndTheAuditCopiesNothingPersonal()
    {
        var person = app.UserInNoTenant(WidgetsClient.Permissions);
        var id = await EnrollAsync(person, NewEmail());

        var writer = await app.ScalarAsOwnerAsync<string>(
            $"SELECT created_by FROM widgets.technicians WHERE id = '{id.Value:D}'"
        );
        var recorded = await app.ScalarAsAuditorAsync<string>(
            $"SELECT fields::text FROM platform.audit_targets WHERE id = '{id.Value:D}'"
        );

        await Assert.That(writer).IsEqualTo(person.Principal.SubjectId);
        await Assert.That(recorded).Contains("""{"code": "email", "hidden": "personal"}""");
        await Assert.That(recorded).DoesNotContain("@");
    }

    private static ContactEmail NewEmail() => ContactEmail.Create($"{Guid.NewGuid():N}@example.com").Value;

    private static ValueTask<TriggerOutcome<Result>> AddAsync(FrappeClient client, Technician technician) =>
        client.ChangeAsync(
            (services, _) =>
            {
                services.GetRequiredService<ITechnicianRepository>().Add(technician);
                return ValueTask.FromResult(Result.Success);
            }
        );

    private static async Task<TechnicianId> EnrollAsync(FrappeClient client, ContactEmail email)
    {
        var technician = Technician.Enroll(TechnicianId.New(), email, Speaks);
        var outcome = await AddAsync(client, technician);
        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        return technician.Id;
    }

    private static async Task<(TechnicianId? Id, ContactEmail? Email)> FindAsync(
        FrappeClient client,
        ContactEmail email
    )
    {
        Technician? found = null;
        await client.ReadAsync(
            async (services, token) =>
            {
                found = await services.GetRequiredService<ITechnicianRepository>().FindByEmailAsync(email, token);
                return Result.Success;
            }
        );
        return (found?.Id, found?.Email);
    }
}
