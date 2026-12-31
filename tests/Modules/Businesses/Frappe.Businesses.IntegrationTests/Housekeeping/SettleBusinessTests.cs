using System.Globalization;
using System.Net;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Identity.Contracts;
using Frappe.Platform.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Businesses.IntegrationTests.Housekeeping;

/// <summary>What is over ends on its own, inside of its business and on record.</summary>
[ClassDataSource<HousekeepingApp>(Shared = SharedType.PerClass)]
[NotInParallel]
public sealed class SettleBusinessTests(HousekeepingApp app)
{
    [Test]
    public async Task ExpiredInvitation_IsEndedByTheClock_AndNobodyIsWrittenTo()
    {
        var (juana, business) = await NewOwnerAsync();
        var address = KnownPeople.NewAddress();
        var invitation = await app.InvitedAsync(juana, business, address);
        await SetAsync(invitation, "expires_at = now() - interval '1 minute'");

        await app.SettleAsync();

        await WaitForAsync(invitation, "ended_at IS NOT NULL");
        await Assert.That(await HistoryOfAsync(business)).Contains("businesses.settle_business|system|");
        await Assert.That(await app.Mailbox.ReadAsync(juana.Email)).IsEmpty();
    }

    [Test]
    public async Task ExpiredOffer_IsEndedByTheClock_AndNobodyIsWrittenTo()
    {
        var (juana, business) = await NewOwnerAsync();
        var martin = await app.JoinAsync(juana, business);
        using var client = app.Proven(juana);
        using var offered = await client.OfferAsync(business, martin);
        offered.EnsureSuccessStatusCode();
        await app.ExecuteAsOwnerAsync(
            $"UPDATE businesses.businesses SET transfer_offer_expires_at = now() WHERE id = '{business}'"
        );

        await app.SettleAsync();

        await FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM businesses.businesses WHERE id = '{business}' AND transfer_offered_to IS NULL"
                ) == 1,
            "the offer is over"
        );
        await Assert.That(await HistoryOfAsync(business)).Contains("businesses.settle_business|system|");
        await Assert
            .That((await app.Mailbox.ReadAsync(juana.Email)).Select(mail => mail.Subject))
            .ContainsOnly(subject => subject is "Martín Gómez ya es parte de La Esquina");
        await Assert.That(await app.Mailbox.ReadAsync(martin.Email)).Count().IsLessThanOrEqualTo(2);
    }

    [Test]
    public async Task ClosedBusiness_IsRemindedOnce_AndThenArchived()
    {
        var (juana, business) = await NewOwnerAsync();
        var martin = await app.JoinAsync(juana, business);
        using var client = app.Proven(juana);
        using var closed = await client.CloseAsync(business);
        closed.EnsureSuccessStatusCode();
        await CloseOnAsync(business, "now() + interval '6 days'");

        await app.SettleAsync();

        var subject = $"La Esquina se cierra del todo el {LastDay(TimeProvider.System.GetUtcNow().AddDays(6))}";
        await app.MailAsync(juana.Email, subject);
        await app.MailAsync(martin.Email, subject);

        // Nothing is due until its days end, however many times the clock goes by.
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var due = await scope
                .ServiceProvider.GetRequiredService<IDueBusinesses>()
                .ListAsync(TimeProvider.System.GetUtcNow(), CancellationToken.None);
            await Assert.That(due).DoesNotContain(new BusinessId(business));
        }

        await CloseOnAsync(business, "now()");
        await app.SettleAsync();

        await FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"SELECT count(*) FROM businesses.businesses WHERE id = '{business}' AND archived_at IS NOT NULL"
                ) == 1,
            "the business is archived"
        );
        using var gone = await client.GetAsync(BusinessSteps.At($"v1/businesses/{business}"));
        await Assert.That(gone.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        var received = await app.Mailbox.ReadAsync(martin.Email);
        await Assert
            .That(
                received
                    .Select(mail => mail.Subject)
                    .Count(one => string.Equals(one, subject, StringComparison.Ordinal))
            )
            .IsEqualTo(1);
    }

    [Test]
    public async Task RefusedLink_IsOnRecordOfNobody_AndItsEndOfTheBusiness()
    {
        var (juana, business) = await NewOwnerAsync();
        var address = KnownPeople.NewAddress();
        var invitation = await app.InvitedAsync(juana, business, address);
        var token = OwnerSteps.TokenOf(await app.MailAsync(address, "Juana te invitó a La Esquina"));
        using var nobody = app.Nobody();
        using var refused = await nobody.UseLinkAsync(token, "refusal");

        await app.SettleAsync();

        await WaitForAsync(invitation, "ended_at IS NOT NULL");
        await Assert.That(await HistoryOfAsync(business)).Contains("businesses.settle_business|system|");
        var recorded = await app.ScalarAsAuditorAsync<string>(
            $"""
            SELECT concat_ws('|', entry.action, entry.actor_type, entry.tenant_id IS NULL, target.fields)
            FROM platform.audit_entries AS entry
            JOIN platform.audit_targets AS target
              ON target.stream = entry.stream AND target.occurred_at = entry.occurred_at AND target.entry_id = entry.id
            WHERE entry.action = 'businesses.refuse_link' AND target.id = '{business}'
            """
        );
        await Assert.That(recorded).StartsWith("businesses.refuse_link|anonymous|t|");
        await Assert.That(recorded).DoesNotContain(address).And.DoesNotContain(token);
    }

    /// <summary>The business passes to Martín before the clock says that Ana did not want to come.</summary>
    [Test]
    public async Task Refusal_IsToldToWhoeverInvited_AlsoWhenTheBusinessIsNoLongerTheirs()
    {
        var (juana, business) = await NewOwnerAsync();
        var martin = await app.JoinAsync(juana, business);
        var ana = app.People.Register("Ana");
        var invitation = await app.InvitedAsync(juana, business, ana.Email);
        using var primary = app.Proven(juana);
        using var chosen = app.Proven(martin);
        using var guest = app.Person(ana);
        using var offered = await primary.OfferAsync(business, martin);
        using var refused = await guest.AnswerAsync(invitation, "refusal");
        using var accepted = await chosen.AnswerOfferAsync(business, "acceptance");
        accepted.EnsureSuccessStatusCode();

        await app.SettleAsync();

        await app.MailAsync(juana.Email, $"{ana.Email} no aceptó tu invitación");
        await Assert
            .That((await app.Mailbox.ReadAsync(martin.Email)).Select(mail => mail.Subject))
            .DoesNotContain($"{ana.Email} no aceptó tu invitación");
    }

    [Test]
    [Arguments("23 hours", 1)]
    [Arguments("25 hours", 0)]
    public async Task EndedInvitation_IsForgottenAfterADay(string age, int left)
    {
        var (juana, business) = await NewOwnerAsync();
        var invitation = await app.InvitedAsync(juana, business, KnownPeople.NewAddress());
        await SetAsync(invitation, $"ended_at = now() - interval '{age}'");

        await app.SettleAsync();

        if (left == 0)
            await WaitForAsync(invitation, "true", rows: 0);

        await Assert.That(await CountAsync(invitation, "true")).IsEqualTo(left);
    }

    /// <summary>As a mail says it: the day it is everywhere.</summary>
    private static string LastDay(DateTimeOffset end) =>
        end.ToOffset(TimeSpan.FromHours(-12)).ToString("d 'de' MMMM 'de' yyyy", CultureInfo.GetCultureInfo("es"));

    private Task CloseOnAsync(Guid business, string when) =>
        app.ExecuteAsOwnerAsync($"UPDATE businesses.businesses SET closes_on = {when} WHERE id = '{business}'");

    private async Task<(IdentityPerson Juana, Guid Business)> NewOwnerAsync()
    {
        var juana = app.People.Register("Juana");
        return (juana, await app.NewBusinessAsync(juana.Id, language: "es"));
    }

    private Task SetAsync(Guid invitation, string change) =>
        app.ExecuteAsOwnerAsync($"UPDATE businesses.owner_invitations SET {change} WHERE id = '{invitation}'");

    private Task<long> CountAsync(Guid invitation, string condition) =>
        app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM businesses.owner_invitations WHERE id = '{invitation}' AND {condition}"
        );

    private Task WaitForAsync(Guid invitation, string condition, int rows = 1) =>
        FrappeApp.WaitUntilAsync(
            async () => await CountAsync(invitation, condition) == rows,
            $"{condition} for {rows} of the invitation"
        );

    private Task<string?> HistoryOfAsync(Guid business) =>
        app.ScalarAsAuditorAsync<string>(
            $"""
            SELECT string_agg(DISTINCT concat_ws('|', action, actor_type) || '|', E'\n')
            FROM platform.audit_entries WHERE tenant_id = '{business}'
            """
        );
}
