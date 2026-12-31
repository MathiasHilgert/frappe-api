using System.Net;
using Frappe.Businesses.Application.Closing.MailBusinessClosed;
using Frappe.Businesses.Application.Closing.MailBusinessReopened;
using Frappe.Businesses.Application.Closing.MailClosingSoon;
using Frappe.Businesses.Application.Invitations.MailInvitationDeclined;
using Frappe.Businesses.Application.Owners.ListOwnerIds;
using Frappe.Businesses.Application.Support.MailBusinessReinstated;
using Frappe.Businesses.Application.Support.MailBusinessSuspended;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Businesses.IntegrationTests.Owners;

/// <summary>A mail waits in a queue, and whoever it is for may be no owner any more when it leaves.</summary>
[ClassDataSource<BusinessesApp>(Shared = SharedType.PerTestSession)]
public sealed class MailOfWhoeverLeftTests(BusinessesApp app)
{
    [Test]
    [Arguments("closed")]
    [Arguments("reopened")]
    [Arguments("closing soon")]
    [Arguments("suspended")]
    [Arguments("reinstated")]
    public async Task MailToEachOwner_IsNotSent_ToWhoeverLeftMeanwhile(string mail)
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        var martin = await app.JoinAsync(juana, business);
        if (mail is "closed" or "closing soon")
            await app.BringToAsync(business, "closing");
        if (mail is "closing soon")
            await app.ExecuteAsOwnerAsync(
                $"UPDATE businesses.businesses SET closed_at = now() - interval '27 days', closes_on = now() + interval '3 days' WHERE id = '{business}'"
            );
        if (mail is "suspended")
            await app.BringToAsync(business, "suspended");

        Func<Task<string?>> compose = mail switch
        {
            "closed" => () => ComposeAsync(business, new BusinessClosedNotification(martin.Id)),
            "reopened" => () => ComposeAsync(business, new BusinessReopenedNotification(martin.Id, juana.Id)),
            "closing soon" => () => ComposeAsync(business, new ClosingSoonNotification(martin.Id)),
            "suspended" => () =>
                ComposeAsync(business, new BusinessSuspendedNotification(martin.Id, SuspensionReason.Misuse)),
            _ => () => ComposeAsync(business, new BusinessReinstatedNotification(martin.Id)),
        };
        await Assert.That(await compose()).IsEqualTo(martin.Email).Because("he is an owner");

        await LeaveAsync(martin, business);

        await Assert.That(await app.OwnersAsync(juana, business)).Count().IsEqualTo(1);
        await Assert.That(await compose()).IsNull().Because("he is no owner any more");
    }

    [Test]
    public async Task InvitationDeclined_IsNotSent_ToWhoeverInvited_AndLeftMeanwhile()
    {
        var juana = app.People.Register("Juana", "Pérez");
        var business = await app.NewBusinessAsync(juana.Id, language: "es");
        var martin = await app.JoinAsync(juana, business);
        var ana = app.People.Register("Ana");
        var invitation = await app.InvitedAsync(juana, business, ana.Email);
        using (var invited = app.Person(ana))
        using (var declined = await invited.AnswerAsync(invitation, "refusal"))
            await Assert.That(declined.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        using (var primary = app.Proven(juana))
        using (var offered = await primary.OfferAsync(business, martin))
            offered.EnsureSuccessStatusCode();
        using (var chosen = app.Proven(martin))
        using (var accepted = await chosen.AnswerOfferAsync(business, "acceptance"))
            accepted.EnsureSuccessStatusCode();
        InvitationDeclinedNotification notification = new(invitation);
        await Assert.That(await ComposeAsync(business, notification)).IsEqualTo(juana.Email).Because("she is an owner");

        await LeaveAsync(juana, business);

        await Assert.That(await app.OwnersAsync(martin, business)).Count().IsEqualTo(1);
        await Assert.That(await ComposeAsync(business, notification)).IsNull().Because("she is no owner any more");
    }

    private async Task LeaveAsync(IdentityPerson person, Guid business)
    {
        using var client = app.Person(person);
        using var left = await client.DeleteAsync(BusinessSteps.At($"v1/businesses/{business}/owners/me"));
        await Assert.That(left.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    /// <summary>Whom the mail goes to when it leaves now, as its subscriber finds out. None when there is no mail.</summary>
    private async Task<string?> ComposeAsync<T>(Guid business, T notification)
        where T : class, INotification
    {
        string? to = null;
        var outcome = await app.SystemFor(new(business))
            .RunAsync<ListOwnerIds, IQueryHandler<ListOwnerIds, Result<OwnerIds>>, Result>(
                async (services, token) =>
                {
                    var composed = await services
                        .GetRequiredService<INotificationComposer<T>>()
                        .ComposeAsync(notification, token);
                    if (composed.IsFailure)
                        return composed.Error;

                    to = (composed.Value?.To as EmailRecipient)?.Address;
                    return Result.Success;
                }
            );
        await Assert.That(outcome.Status.ToString()).IsEqualTo("Succeeded");
        return to;
    }
}
