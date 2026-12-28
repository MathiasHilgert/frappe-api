using System.Net;
using System.Text.Json;
using Frappe.Platform.Http;

namespace Frappe.Widgets.IntegrationTests.Deliveries;

/// <summary>Nobody signs in to a route of a provider, so nothing else would notice that its headers are wrong.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class WebhookRouteTests(WidgetsApp app)
{
    [Test]
    public async Task Provider_WithNoKey_Answers400()
    {
        using var client = app.Http(tenant: await app.NewTenantAsync());

        using var response = await DeliverAsync(client, key: null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(problem.GetProperty("code").GetString()).IsEqualTo(ErrorProblems.InvalidIdempotencyKeyCode);
    }

    [Test]
    public async Task Provider_ThatRepeatsItsKey_GetsTheAnswerItGot()
    {
        using var client = app.Http(tenant: await app.NewTenantAsync());

        using var first = await DeliverAsync(client, key: "one-key");
        using var again = await DeliverAsync(client, key: "one-key");

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await again.Content.ReadAsStringAsync()).IsEqualTo(await first.Content.ReadAsStringAsync());
    }

    private static async Task<HttpResponseMessage> DeliverAsync(HttpClient client, string? key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("widget-deliveries", UriKind.Relative));
        request.Content = JsonContent.Create(new { parcel = "one" });
        if (key is not null)
            request.Headers.Add(IdempotencyMetadata.Header, key);

        return await client.SendAsync(request);
    }
}
