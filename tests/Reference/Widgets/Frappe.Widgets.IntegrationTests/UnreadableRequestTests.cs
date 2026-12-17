using System.Net;
using System.Text;
using System.Text.Json;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// A request the framework cannot read never reaches the endpoint: the platform answers it, runs nothing and
/// stores nothing, with or without an idempotency key.
/// </summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class UnreadableRequestTests(WidgetsApp app)
{
    private const string Valid = """{ "name": "Sprocket", "parts": [{ "name": "Bolt", "quantity": 4 }] }""";

    [Test]
    [Arguments("""{ "name": "Sprocket", "parts": [""")]
    [Arguments("""{ "name": "Sprocket", "parts": [{ "name": "Bolt", "quantity": "4" }] }""")]
    public async Task Body_ThatCannotBeRead_Answers400_RunsNothing_AndHoldsNoKey(string body)
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);

        using var unreadable = await PostAsync(client, body, "key-1");
        using var retried = await PostAsync(client, Valid, "key-1");

        using var problem = JsonDocument.Parse(await unreadable.Content.ReadAsStringAsync());
        await Assert.That(unreadable.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(unreadable.Content.Headers.ContentType!.MediaType).IsEqualTo("application/problem+json");
        await Assert.That(problem.RootElement.GetProperty("code").GetString()).IsEqualTo("platform.request.invalid");
        await Assert.That(problem.RootElement.GetProperty("errors").GetArrayLength()).IsEqualTo(0);
        await Assert.That(problem.RootElement.TryGetProperty("traceId", out _)).IsTrue();

        // The key was never reserved: the corrected request runs, it is not told its key was used.
        await Assert.That(retried.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert
            .That(await app.ScalarAsRuntimeAsync<long>(tenant, "SELECT count(*) FROM widgets.widgets"))
            .IsEqualTo(1);
    }

    [Test]
    public async Task RouteValue_ThatIsNotAnId_Answers400()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);

        using var read = await client.GetAsync(new Uri("widgets/not-an-id", UriKind.Relative));
        using var archived = await client.PostAsync(
            new Uri("widgets/not-an-id/archive", UriKind.Relative),
            content: null
        );

        using var problem = JsonDocument.Parse(await read.Content.ReadAsStringAsync());
        await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(archived.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(problem.RootElement.GetProperty("code").GetString()).IsEqualTo("platform.request.invalid");
    }

    [Test]
    public async Task RouteValue_ThatIsNotAnId_OnAnIdempotentEndpoint_HoldsNoKey()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri("widgets/not-an-id/inspections", UriKind.Relative)
        );
        request.Headers.Add("Idempotency-Key", "key-1");

        using var response = await client.SendAsync(request);

        // Nothing ran, so there is nothing a retry could be answered with.
        var keys = await app.ScalarAsRuntimeAsync<long>(tenant, "SELECT count(*) FROM platform.idempotency_keys");
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(keys).IsEqualTo(0);
    }

    [Test]
    public async Task RouteValue_ThatIsNotAnId_IsAnsweredBeforeAnythingIsAuthorized()
    {
        using var client = app.HttpFor(await app.NewTenantAsync());

        using var response = await client.GetAsync(new Uri("widgets/not-an-id", UriKind.Relative));

        // The caller may read nothing here, but there is no widget to refuse: the request itself is wrong.
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task UnreadableRequest_ToAnotherTenant_IsStillNotFound()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.Http(
            new TestSession { Memberships = [await app.NewTenantAsync()], Permissions = WidgetsClient.Permissions },
            tenant
        );

        using var response = await client.GetAsync(new Uri("widgets/not-an-id", UriKind.Relative));

        // Whether the tenant exists is never revealed, whatever else is wrong with the request.
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string body, string? key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("widgets", UriKind.Relative));
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        if (key is not null)
            request.Headers.Add("Idempotency-Key", key);

        return await client.SendAsync(request);
    }
}
