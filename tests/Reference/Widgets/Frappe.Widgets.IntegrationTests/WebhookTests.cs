using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// A provider webhook is verified, stored encrypted and answered at once. One that cannot be verified is
/// answered 401 and leaves nothing behind.
/// </summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class WebhookTests(WidgetsApp app)
{
    /// <summary>It names no event, so the relay refuses it: the row keeps its payload for these tests to look at.</summary>
    private const string Payload = """{ "inspection": "passed", "inspector": "needle-in-the-payload" }""";

    [Test]
    public async Task VerifiedDelivery_IsAnswered200_AndStoredEncrypted()
    {
        var id = NewId();

        using var response = await DeliverAsync(id, Payload, Sign(id, Payload));

        var stored = await app.ScalarAsOwnerAsync<byte[]>(
            $"SELECT payload FROM widgets.webhook_inbox WHERE provider = 'acme' AND notification_id = '{id}'"
        );
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(Encoding.Latin1.GetString(stored!)).DoesNotContain("needle-in-the-payload");
        await Assert.That(await ReadAsync(id)).IsEquivalentTo(Encoding.UTF8.GetBytes(Payload));
    }

    [Test]
    public async Task RepeatedDelivery_IsAnswered200_AndStoredOnce()
    {
        var id = NewId();
        const string Second = """{ "inspection": "failed" }""";

        using var first = await DeliverAsync(id, Payload, Sign(id, Payload));
        using var repeated = await DeliverAsync(id, Second, Sign(id, Second));

        // The provider is answered the same; what it delivered first is what is kept.
        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(repeated.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await RowsAsync(id)).IsEqualTo(1);
        await Assert.That(await ReadAsync(id)).IsEquivalentTo(Encoding.UTF8.GetBytes(Payload));
    }

    [Test]
    public async Task UnsignedDelivery_IsAnswered401_AndNeverStored()
    {
        var id = NewId();

        using var response = await DeliverAsync(id, Payload, signature: null);

        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert
            .That(problem.RootElement.GetProperty("code").GetString())
            .IsEqualTo("platform.request.unauthenticated");
        await Assert.That(await RowsAsync(id)).IsEqualTo(0);
    }

    [Test]
    public async Task Delivery_WhoseBodyWasChanged_IsAnswered401_AndNeverStored()
    {
        var id = NewId();

        using var response = await DeliverAsync(id, Payload + " ", Sign(id, Payload));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(await RowsAsync(id)).IsEqualTo(0);
    }

    [Test]
    public async Task Delivery_ReplayedUnderAnotherId_IsAnswered401_AndNeverStored()
    {
        var id = NewId();
        var other = NewId();

        using var response = await DeliverAsync(other, Payload, Sign(id, Payload));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(await RowsAsync(other)).IsEqualTo(0);
    }

    [Test]
    [Arguments("not-hex")]
    [Arguments("abcd")]
    [Arguments("")]
    public async Task Delivery_WithASignatureThatIsNotOne_IsAnswered401(string signature)
    {
        var id = NewId();

        using var response = await DeliverAsync(id, Payload, signature);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(await RowsAsync(id)).IsEqualTo(0);
    }

    [Test]
    public async Task VerifiedDelivery_WithAnAuthorizationHeaderOfTheProvider_IsNotReadAsASession()
    {
        var id = NewId();

        using var response = await DeliverAsync(
            id,
            Payload,
            Sign(id, Payload),
            new AuthenticationHeaderValue("Basic", "YWNtZTphY21l")
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await RowsAsync(id)).IsEqualTo(1);
    }

    [Test]
    public async Task Webhook_OfAnUnknownProvider_HasNoRoute_AndOnlyPostIsReceived()
    {
        using var client = app.Http();
        using var content = new StringContent(Payload);

        using var unknown = await client.PostAsync(new Uri("/webhooks/nobody", UriKind.Relative), content);
        using var read = await client.GetAsync(new Uri("/webhooks/acme", UriKind.Relative));

        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.MethodNotAllowed);
    }

    [Test]
    public async Task StoredPayload_MovedToAnotherNotification_DoesNotDecrypt()
    {
        var id = NewId();
        var other = NewId();
        using var first = await DeliverAsync(id, Payload, Sign(id, Payload));
        using var second = await DeliverAsync(other, Payload, Sign(other, Payload));

        await app.ExecuteAsOwnerAsync(
            $"""
            UPDATE widgets.webhook_inbox SET payload = (
                SELECT payload FROM widgets.webhook_inbox WHERE notification_id = '{id}'
            ) WHERE notification_id = '{other}'
            """
        );

        await Assert.That(() => ReadAsync(other)).Throws<CryptographicException>();
    }

    private static string NewId() => $"evt_{Guid.CreateVersion7():N}";

    private static string Sign(string id, string body) =>
        Convert.ToHexStringLower(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(WidgetsApp.AcmeSecret), Encoding.UTF8.GetBytes($"{id}.{body}"))
        );

    private async Task<HttpResponseMessage> DeliverAsync(
        string id,
        string body,
        string? signature,
        AuthenticationHeaderValue? authorization = null
    )
    {
        using var client = app.Http();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/webhooks/acme", UriKind.Relative));
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        request.Headers.Add("Acme-Notification-Id", id);
        request.Headers.Authorization = authorization;
        if (signature is not null)
            request.Headers.TryAddWithoutValidation("Acme-Signature", signature);

        return await client.SendAsync(request);
    }

    private Task<byte[]?> ReadAsync(string id) => app.ReadWebhookAsync("widgets", "acme", id);

    private Task<long> RowsAsync(string id) =>
        app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM widgets.webhook_inbox WHERE provider = 'acme' AND notification_id = '{id}'"
        );
}
