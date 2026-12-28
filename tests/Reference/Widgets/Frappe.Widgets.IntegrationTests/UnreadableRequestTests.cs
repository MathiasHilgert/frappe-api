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
    private const string Truncated = """{ "name": "Sprocket", "parts": [""";
    private const string WrongType = """{ "name": "Sprocket", "parts": [{ "name": "Bolt", "quantity": "4" }] }""";
    private const string Unknown =
        """{ "name": "Sprocket", "colour": "red", "parts": [{ "name": "Bolt", "quantity": 4 }] }""";
    private const string UnknownInside =
        """{ "name": "Sprocket", "parts": [{ "name": "Bolt", "quantity": 4, "size": 1 }] }""";
    private const string Valid = """{ "name": "Sprocket", "parts": [{ "name": "Bolt", "quantity": 4 }] }""";

    [Test]
    [Arguments("not json", null)]
    [Arguments(Truncated, "parts[0]")]
    [Arguments(WrongType, "parts[0].quantity")]
    [Arguments(Unknown, "colour")]
    [Arguments(UnknownInside, "parts[0].size")]
    public async Task Body_ThatCannotBeRead_Answers400_RunsNothing_AndHoldsNoKey(string body, string? field)
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);

        using var unreadable = await PostAsync(client, body, "key-1");
        using var retried = await PostAsync(client, Valid, "key-1");

        var answer = await unreadable.Content.ReadAsStringAsync();
        using var problem = JsonDocument.Parse(answer);
        await Assert.That(unreadable.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(unreadable.Content.Headers.ContentType!.MediaType).IsEqualTo("application/problem+json");
        await Assert.That(problem.RootElement.GetProperty("code").GetString()).IsEqualTo("platform.request.invalid");
        await Assert.That(problem.RootElement.GetProperty("detail").GetString()).IsNotEmpty();
        await Assert.That(problem.RootElement.TryGetProperty("traceId", out _)).IsTrue();

        // One list, the platform's: the field that could not be read when there is one, and nothing of .NET.
        string[] fields = [.. problem.RootElement.GetProperty("errors").EnumerateArray().Select(Field)];
        await Assert.That(answer.Split("\"errors\"").Length).IsEqualTo(2);
        await Assert.That(fields).IsEquivalentTo(field is null ? [] : new[] { field });
        await Assert.That(answer).DoesNotContain("System.");
        await Assert.That(answer).DoesNotContain("Request");

        // The key was never reserved: the corrected request runs, it is not told its key was used.
        await Assert.That(retried.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert
            .That(await app.ScalarAsRuntimeAsync<long>(tenant, "SELECT count(*) FROM widgets.widgets"))
            .IsEqualTo(1);
    }

    [Test]
    public async Task MethodOrMediaType_TheEndpointDoesNotTake_IsAnsweredWithADetail()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        using var asText = new HttpRequestMessage(HttpMethod.Post, new Uri("widgets", UriKind.Relative))
        {
            Content = new StringContent(Valid, Encoding.UTF8, "text/plain"),
        };
        asText.Headers.Add("Idempotency-Key", "key-1");

        using var deleted = await client.DeleteAsync(new Uri("widgets", UriKind.Relative));
        using var unsupported = await client.SendAsync(asText);

        using var method = JsonDocument.Parse(await deleted.Content.ReadAsStringAsync());
        using var media = JsonDocument.Parse(await unsupported.Content.ReadAsStringAsync());
        await Assert.That(deleted.StatusCode).IsEqualTo(HttpStatusCode.MethodNotAllowed);
        await Assert.That(unsupported.StatusCode).IsEqualTo(HttpStatusCode.UnsupportedMediaType);
        await Assert.That(method.RootElement.GetProperty("detail").GetString()).IsNotEmpty();
        await Assert.That(media.RootElement.GetProperty("detail").GetString()).IsNotEmpty();
        await Assert
            .That(media.RootElement.GetProperty("code").GetString())
            .IsEqualTo("platform.request.unsupported_media_type");
    }

    [Test]
    [Arguments("application/json; charset=\"utf-8\"", HttpStatusCode.Created)]
    [Arguments("application/json; charset=UTF8", HttpStatusCode.Created)]
    [Arguments("application/json; charset=utf-8", HttpStatusCode.Created)]
    [Arguments("application/json; charset=iso-8859-1", HttpStatusCode.Created)]
    [Arguments("application/json; charset=nope", HttpStatusCode.UnsupportedMediaType)]
    [Arguments("application/json; charset=utf-7", HttpStatusCode.UnsupportedMediaType)]
    [Arguments("application/json; charset=", HttpStatusCode.UnsupportedMediaType)]
    public async Task Body_InAnAlphabetThePlatformDoesNotKnow_IsNoMistakeOfTheServer(string type, HttpStatusCode status)
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri("widgets", UriKind.Relative))
        {
            Content = new ByteArrayContent(Encoding.UTF8.GetBytes(Valid)),
        };
        request.Content.Headers.TryAddWithoutValidation("Content-Type", type);
        request.Headers.Add("Idempotency-Key", "key-1");

        using var response = await client.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(status);
        if (status is HttpStatusCode.UnsupportedMediaType)
            await Assert
                .That(await response.Content.ReadAsStringAsync())
                .Contains("platform.request.unsupported_media_type");
    }

    [Test]
    public async Task RouteValue_ThatIsNotAnId_Answers400()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);

        using var read = await client.GetAsync(new Uri("widgets/not-an-id", UriKind.Relative));
        using var archived = await client.PostAsync(
            new Uri("widgets/not-an-id/archival", UriKind.Relative),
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

    private static string Field(JsonElement error)
    {
        var code = error.GetProperty("code").GetString();
        if (!string.Equals(code, "platform.request.field_unreadable", StringComparison.Ordinal))
            throw new InvalidOperationException("A field the framework could not read has the code that says so.");

        return error.GetProperty("field").GetString()!;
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
