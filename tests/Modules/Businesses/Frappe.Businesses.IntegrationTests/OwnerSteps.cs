using System.Text.Json;
using Frappe.Identity.Contracts;
using Frappe.Platform.Http;
using Frappe.Platform.Scheduling;
using Frappe.Platform.Testing;

namespace Frappe.Businesses.IntegrationTests;

/// <summary>What owners do with the others, and what whoever is invited does.</summary>
internal static class OwnerSteps
{
    /// <summary>Somebody who has just written their password.</summary>
    public static HttpClient Proven(this BusinessesApp app, IdentityPerson person) =>
        app.Http(new TestSession { Subject = person.Id.ToString("D"), ProvenAt = TimeProvider.System.GetUtcNow() });

    public static HttpClient Person(this BusinessesApp app, IdentityPerson person) => app.Person(person.Id);

    /// <summary>Whoever has a link and no session.</summary>
    public static HttpClient Nobody(this BusinessesApp app) => app.Http();

    public static async Task<HttpResponseMessage> InviteAsync(this HttpClient client, Guid business, string email)
    {
        using HttpRequestMessage request = new(
            HttpMethod.Post,
            BusinessSteps.At($"v1/businesses/{business}/owner-invitations")
        );
        request.Headers.Add(IdempotencyMetadata.Header, Guid.CreateVersion7().ToString("D"));
        request.Content = JsonContent.Create(new { email });
        return await client.SendAsync(request);
    }

    /// <summary>The id of an invitation that was sent.</summary>
    public static async Task<Guid> InvitedAsync(
        this BusinessesApp app,
        IdentityPerson owner,
        Guid business,
        string email
    )
    {
        using var client = app.Proven(owner);
        using var response = await client.InviteAsync(business, email);
        response.EnsureSuccessStatusCode();
        return (await response.JsonAsync()).GetProperty("id").GetGuid();
    }

    public static async Task<HttpResponseMessage> AnswerAsync(this HttpClient client, Guid invitation, string answer) =>
        await client.PostAsync(BusinessSteps.At($"v1/me/owner-invitations/{invitation}/{answer}"), content: null);

    public static Task<HttpResponseMessage> UseLinkAsync(this HttpClient client, string token, string what) =>
        client.PostAsJsonAsync(BusinessSteps.At($"v1/owner-invitations/{what}"), new { token });

    /// <summary>Somebody with an account becomes an owner of that business.</summary>
    public static async Task<IdentityPerson> JoinAsync(
        this BusinessesApp app,
        IdentityPerson owner,
        Guid business,
        string givenName = "Martín"
    )
    {
        var person = app.People.Register(givenName, "Gómez");
        var invitation = await app.InvitedAsync(owner, business, person.Email);
        using var client = app.Person(person);
        using var accepted = await client.AnswerAsync(invitation, "acceptance");
        accepted.EnsureSuccessStatusCode();
        return person;
    }

    /// <summary>Offers the business to one of its owners.</summary>
    public static Task<HttpResponseMessage> OfferAsync(this HttpClient client, Guid business, IdentityPerson person) =>
        client.OfferAsync(business, new { personId = person.Id });

    public static async Task<HttpResponseMessage> OfferAsync(this HttpClient client, Guid business, object body)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, TransferAt(business));
        request.Headers.Add(IdempotencyMetadata.Header, Guid.CreateVersion7().ToString("D"));
        request.Content = JsonContent.Create(body, body.GetType());
        return await client.SendAsync(request);
    }

    public static Task<HttpResponseMessage> AnswerOfferAsync(this HttpClient client, Guid business, string answer) =>
        client.PostAsync(TransferAt(business, $"/{answer}"), content: null);

    public static Uri TransferAt(Guid business, string answer = "") =>
        BusinessSteps.At($"v1/businesses/{business}/ownership-transfer{answer}");

    /// <summary>The primary owner closes the business.</summary>
    public static async Task<HttpResponseMessage> CloseAsync(this HttpClient client, Guid business)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, BusinessSteps.At($"v1/businesses/{business}/closure"));
        request.Headers.Add(IdempotencyMetadata.Header, Guid.CreateVersion7().ToString("D"));
        return await client.SendAsync(request);
    }

    public static Task<HttpResponseMessage> ReopenAsync(this HttpClient client, Guid business) =>
        client.PostAsync(BusinessSteps.At($"v1/businesses/{business}/reopening"), content: null);

    /// <summary>
    /// What the clock does every ten minutes. It runs once at a time, and the one of another test may have looked before
    /// this one asked: it waits for its turn.
    /// </summary>
    public static async Task SettleAsync(this BusinessesApp app)
    {
        var outcome = JobOutcome.Skipped;
        await FrappeApp.WaitUntilAsync(
            async () =>
            {
                outcome = await app.Launcher.RunAsync(
                    "businesses.find_businesses_to_settle",
                    TimeProvider.System.GetUtcNow(),
                    CancellationToken.None
                );
                return outcome is not JobOutcome.Skipped;
            },
            "the clock has its turn"
        );
        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
    }

    /// <summary>The mail with that subject, once it arrives.</summary>
    public static async Task<DeliveredEmail> MailAsync(
        this BusinessesApp app,
        string address,
        string subject,
        int copies = 1
    )
    {
        IReadOnlyList<DeliveredEmail> mails = [];
        await FrappeApp.WaitUntilAsync(
            async () =>
            {
                mails =
                [
                    .. (await app.Mailbox.ReadAsync(address)).Where(mail =>
                        string.Equals(mail.Subject, subject, StringComparison.Ordinal)
                    ),
                ];
                return mails.Count >= copies;
            },
            $"'{subject}' reaches {address}"
        );
        return mails[0];
    }

    /// <summary>The secret of the link of a mail.</summary>
    public static string TokenOf(DeliveredEmail mail) =>
        mail.Text.Split("https://console.test/invitations#token=")[1].Split('\n')[0].Trim();

    /// <summary>The ids of the owners a business has, as one of them sees them.</summary>
    public static async Task<IReadOnlyList<JsonElement>> OwnersAsync(
        this BusinessesApp app,
        IdentityPerson owner,
        Guid business
    )
    {
        using var client = app.Person(owner);
        return [.. (await client.JsonAsync($"v1/businesses/{business}/owners")).GetProperty("items").EnumerateArray()];
    }
}
