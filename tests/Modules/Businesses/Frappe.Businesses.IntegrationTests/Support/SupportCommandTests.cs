using System.Net;
using System.Text.Json;
using Frappe.Identity.Contracts;

namespace Frappe.Businesses.IntegrationTests.Support;

/// <summary>What whoever runs the platform does to a business, and what its owners see of it.</summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class SupportCommandTests(BusinessesApp app)
{
    [Test]
    public async Task SuspendedBusiness_IsOnlyLookedAt_AndItsOwnersAreToldOneOfTheReasons()
    {
        var (juana, martin, business) = await NewPairAsync();
        await app.InvitedAsync(juana, business, KnownPeople.NewAddress());
        using var primary = app.Proven(juana);

        await app.SupportAsync(business, "suspend-business", "--category", "identity");

        await Assert.That(await StateAsync(juana, business)).IsEqualTo("suspended");
        using var edited = await primary.EditAsync(business, new { name = "La Otra" });
        await Assert.That(edited.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        foreach (var person in new[] { juana, martin })
        {
            var told = await app.MailAsync(person.Email, "Suspendimos La Esquina");
            await Assert
                .That(told.Text)
                .Contains("si su nombre o su logo son de otro negocio")
                .And.Contains("support@frappe.la")
                .And.DoesNotContain(SupportSteps.Reason);
        }

        var shown = await app.ShowAsync(business);
        await Assert.That(shown.GetProperty("suspensionReason").GetString()).IsEqualTo("identity");
        await Assert.That(shown.GetProperty("openInvitations").GetInt32()).IsEqualTo(0);

        await app.SupportAsync(business, "reinstate-business");

        await Assert.That(await StateAsync(juana, business)).IsEqualTo("open");
        var back = await app.MailAsync(martin.Email, "Levantamos la suspensión de La Esquina");
        await Assert.That(back.Text).Contains("Todo funciona como antes");
        await app.MailAsync(juana.Email, "Levantamos la suspensión de La Esquina");
    }

    [Test]
    [Arguments("abuse")]
    [Arguments("Identity")]
    [Arguments("")]
    public async Task ReasonThatIsNotInTheList_ChangesNothing(string category)
    {
        var (juana, _, business) = await NewPairAsync();

        var (exit, _) = await app.RunAsync("suspend-business", "--tenant", $"{business}", "--category", category);

        await Assert.That(exit).IsEqualTo(1);
        await Assert.That(await StateAsync(juana, business)).IsEqualTo("open");
    }

    [Test]
    public async Task ArchivedBusiness_ComesBack_AndItsOwnersAreTold()
    {
        var (juana, martin, business) = await NewPairAsync();
        await app.BringToAsync(business, "archived");

        await app.SupportAsync(business, "recover-business");

        await Assert.That(await StateAsync(juana, business)).IsEqualTo("open");
        await Assert.That(await app.OwnersAsync(martin, business)).Count().IsEqualTo(2);
        foreach (var person in new[] { juana, martin })
        {
            var told = await app.MailAsync(person.Email, "La Esquina volvió a abrir");
            await Assert.That(told.Text).Contains("Soporte lo recuperó.");
        }

        var (again, _) = await app.RunAsync("recover-business", "--tenant", $"{business}");
        await Assert.That(again).IsEqualTo(1);
    }

    /// <summary>It names nobody, and what was looked at is in the audit of the business.</summary>
    [Test]
    public async Task ShownBusiness_SaysItsOwnersByTheirIds()
    {
        var (juana, martin, business) = await NewPairAsync();
        using var primary = app.Proven(juana);
        using var offered = await primary.OfferAsync(business, martin);
        offered.EnsureSuccessStatusCode();
        var logo = await app.LogoAsync(primary, business);

        var lines = await app.SupportAsync(business, "show-business");

        var shown = JsonSerializer.Deserialize<JsonElement>(lines.Single());
        await Assert.That(shown.GetProperty("name").GetString()).IsEqualTo("La Esquina");
        await Assert.That(shown.GetProperty("logoUrl").GetString()).IsEqualTo(logo.GetProperty("smallUrl").GetString());
        await Assert.That(shown.GetProperty("state").GetString()).IsEqualTo("open");
        await Assert.That(shown.GetProperty("offeredTo").GetGuid()).IsEqualTo(martin.Id);
        await Assert
            .That(
                shown
                    .GetProperty("owners")
                    .EnumerateArray()
                    .Select(owner =>
                        (owner.GetProperty("personId").GetGuid(), owner.GetProperty("isPrimary").GetBoolean())
                    )
            )
            .IsEquivalentTo([(juana.Id, true), (martin.Id, false)]);
        await Assert.That(shown.TryGetProperty("erasure", out _)).IsFalse();
        await Assert.That(lines.Single()).DoesNotContain(juana.Email).And.DoesNotContain("Pérez");
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<long>(
                    $"""
                    SELECT count(*) FROM platform.audit_entries AS entry
                    JOIN platform.audit_targets AS target ON target.entry_id = entry.id
                    WHERE entry.tenant_id = '{business}' AND entry.action LIKE 'businesses.show_business%'
                      AND entry.actor_type = 'operator' AND target.type = 'businesses.business' AND target.id = '{business}'
                    """
                )
            )
            .IsEqualTo(1);
    }

    /// <summary>Its pictures are taken down with it, so an address of one would show nothing.</summary>
    [Test]
    [Arguments("suspended")]
    [Arguments("closing")]
    [Arguments("archived")]
    public async Task ShownBusinessThatIsNotOpen_GivesNoAddressOfItsLogo(string state)
    {
        var (juana, _, business) = await NewPairAsync();
        using var primary = app.Proven(juana);
        await app.LogoAsync(primary, business);
        await app.BringToAsync(business, state);

        var shown = await app.ShowAsync(business);

        await Assert.That(shown.GetProperty("state").GetString()).IsEqualTo(state);
        await Assert.That(shown.TryGetProperty("logoUrl", out _)).IsFalse();
    }

    [Test]
    public async Task RaisedLimit_LetsThatPersonHaveMore()
    {
        var juana = app.People.Register("Juana");
        using var client = app.Person(juana);
        for (var number = 0; number < 10; number++)
        {
            using var made = await client.CreateAsync(BusinessSteps.Named($"Local {number}"));
            made.EnsureSuccessStatusCode();
        }

        using var eleventh = await client.CreateAsync(BusinessSteps.Named("Local 11"));
        var (exit, _) = await app.RunAsync("raise-business-limit", "--person", $"{juana.Id}", "--limit", "11");
        using var now = await client.CreateAsync(BusinessSteps.Named("Local 11"));
        using var twelfth = await client.CreateAsync(BusinessSteps.Named("Local 12"));
        var (corrected, _) = await app.RunAsync("raise-business-limit", "--person", $"{juana.Id}", "--limit", "10");

        await Assert.That(eleventh.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That((exit, corrected)).IsEqualTo((0, 0));
        await Assert.That(now.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(twelfth.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await twelfth.ProblemAsync()).Contains("businesses.business.limit_reached");
        await Assert
            .That(
                await app.ScalarAsAuditorAsync<string>(
                    $"""
                    SELECT target.fields::text FROM platform.audit_targets AS target
                    JOIN platform.audit_entries AS entry ON entry.id = target.entry_id
                    WHERE target.id = '{juana.Id}' AND entry.actor_type = 'operator'
                    """
                )
            )
            .Contains("raised_to")
            .And.Contains("11");
    }

    [Test]
    [Arguments("9")]
    [Arguments("1001")]
    [Arguments("-20")]
    [Arguments("many")]
    public async Task LimitNobodyMayHave_IsRefused(string limit)
    {
        var juana = app.People.Register("Juana");

        var (exit, _) = await app.RunAsync("raise-business-limit", "--person", $"{juana.Id}", "--limit", limit);
        var (unknown, _) = await app.RunAsync("raise-business-limit", "--person", $"{Guid.NewGuid()}", "--limit", "20");

        await Assert.That((exit, unknown)).IsEqualTo((1, 1));
    }

    private async Task<string?> StateAsync(IdentityPerson owner, Guid business)
    {
        using var client = app.Person(owner);
        return (await client.JsonAsync($"v1/businesses/{business}")).GetProperty("state").GetString();
    }

    private async Task<(IdentityPerson Juana, IdentityPerson Martin, Guid Business)> NewPairAsync()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        return (juana, await app.JoinAsync(juana, business), business);
    }
}
