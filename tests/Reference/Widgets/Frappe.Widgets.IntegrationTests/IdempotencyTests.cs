using System.Net;
using System.Text.Json;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A request repeated with the same <c>Idempotency-Key</c> has one effect and one answer.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class IdempotencyTests(WidgetsApp app)
{
    private const string Replayed = "Idempotent-Replayed";

    [Test]
    public async Task SameKeyTwice_HasOneEffect_AndTheSecondAnswerIsTheFirst()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);

        using var first = await PostAsync(client, "key-1", "Sprocket");
        using var second = await PostAsync(client, "key-1", "Sprocket");

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(first.Headers.Contains(Replayed)).IsFalse();
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(second.Headers.Contains(Replayed)).IsTrue();
        await Assert.That(second.Headers.Location).IsEqualTo(first.Headers.Location);
        await Assert.That(await second.Content.ReadAsStringAsync()).IsEqualTo(await first.Content.ReadAsStringAsync());
        await Assert.That(second.Content.Headers.ContentType).IsEqualTo(first.Content.Headers.ContentType);
        await Assert.That(await CountAsync(tenant)).IsEqualTo(1);
    }

    [Test]
    public async Task SameKeyTwice_OnAnEffectNothingElseMakesUnique_HasOneEffect()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        using var created = await PostAsync(client, "created", "Sprocket");
        var inspections = new Uri(
            $"widgets/{await created.Content.ReadFromJsonAsync<Guid>()}/inspections",
            UriKind.Relative
        );
        var before = await MessagesAsync(tenant);

        using var first = await PostAsync(client, inspections, "key-1");
        using var second = await PostAsync(client, inspections, "key-1");
        using var other = await PostAsync(client, inspections, "key-2");

        // Asking twice for an inspection is allowed; only the key makes the second request the first one.
        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(second.Headers.Contains(Replayed)).IsTrue();
        await Assert.That(second.Headers.Location).IsEqualTo(first.Headers.Location);
        await Assert.That(other.Headers.Contains(Replayed)).IsFalse();
        await Assert.That(await MessagesAsync(tenant) - before).IsEqualTo(2);
    }

    [Test]
    public async Task SameKey_WithADifferentBody_Answers422_AndHasNoEffect()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        using var first = await PostAsync(client, "key-1", "Sprocket");

        using var second = await PostAsync(client, "key-1", "Cog");

        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await CodeAsync(second)).IsEqualTo("platform.request.idempotency_key_reused");
        await Assert.That(await CountAsync(tenant)).IsEqualTo(1);
    }

    [Test]
    public async Task SameKey_WhileTheFirstRequestIsInProgress_Answers409Immediately()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        app.Gate.HoldNext(tenant);
#pragma warning disable CA2025 // The request is awaited below, before its client is disposed.
        var held = PostAsync(client, "key-1", "Sprocket");
#pragma warning restore CA2025
        await app.Gate.Reached(tenant);

        using var duplicate = await PostAsync(client, "key-1", "Sprocket");
        app.Gate.Release(tenant);
        using var first = await held;

        await Assert.That(duplicate.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await CodeAsync(duplicate)).IsEqualTo("platform.request.idempotency_in_progress");
        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await CountAsync(tenant)).IsEqualTo(1);
    }

    [Test]
    public async Task ExpiredLease_LetsARetryRun_AndTheRequestThatLostItHasNoEffect()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        app.Gate.HoldNext(tenant);
#pragma warning disable CA2025 // The request is awaited below, before its client is disposed.
        var stuck = PostAsync(client, "key-1", "Sprocket");
#pragma warning restore CA2025
        await app.Gate.Reached(tenant);

        // As if the host died mid-request and thirty seconds went by: the key is still held, its lease is over.
        await app.ExecuteAsOwnerAsync(
            $"UPDATE platform.idempotency_keys SET lease_expires_at = now() - interval '1 second' WHERE tenant_id = '{tenant}'"
        );
        using var retry = await PostAsync(client, "key-1", "Sprocket");
        app.Gate.Release(tenant);
        using var late = await stuck;
        using var again = await PostAsync(client, "key-1", "Sprocket");

        await Assert.That(retry.StatusCode).IsEqualTo(HttpStatusCode.Created);
        // The request that lost its lease is a duplicate of one in progress: it never reaches the commit, where
        // the unique name would have stopped it anyway.
        await Assert.That(late.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await CodeAsync(late)).IsEqualTo("platform.request.idempotency_in_progress");
        await Assert.That(again.Headers.Location).IsEqualTo(retry.Headers.Location);
        await Assert.That(await CountAsync(tenant)).IsEqualTo(1);
    }

    /// <summary>
    /// Whoever sends it again in another language is answered what was said the first time, and told in which one that
    /// was.
    /// </summary>
    [Test]
    public async Task ReplayedAnswer_SaysTheLanguageItIsIn()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("es");
        using var first = await PostAsync(client, "key-1", name: " ");
        client.DefaultRequestHeaders.AcceptLanguage.Clear();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");

        using var second = await PostAsync(client, "key-1", name: " ");

        await Assert.That(second.Headers.Contains(Replayed)).IsTrue();
        await Assert.That(await second.Content.ReadAsStringAsync()).Contains("El nombre está vacío");
        await Assert.That(second.Content.Headers.ContentLanguage).IsEquivalentTo(["es"]);
    }

    [Test]
    public async Task ClientError_IsStored_AndReplayed()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);

        using var first = await PostAsync(client, "key-1", name: " ");
        using var second = await PostAsync(client, "key-1", name: " ");

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(second.Headers.Contains(Replayed)).IsTrue();
        await Assert.That(await second.Content.ReadAsStringAsync()).IsEqualTo(await first.Content.ReadAsStringAsync());
        await Assert.That(second.Content.Headers.ContentType!.MediaType).IsEqualTo("application/problem+json");
    }

    [Test]
    public async Task ServerError_IsNeverStored_AndReleasesTheKey()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        app.Gate.FailNext(tenant);

        using var failed = await PostAsync(client, "key-1", "Sprocket");
        using var retry = await PostAsync(client, "key-1", "Sprocket");

        await Assert.That(failed.StatusCode).IsEqualTo(HttpStatusCode.InternalServerError);
        await Assert.That(retry.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(retry.Headers.Contains(Replayed)).IsFalse();
        await Assert.That(await CountAsync(tenant)).IsEqualTo(1);
    }

    [Test]
    public async Task Key_IsScopedByTenantAndByPrincipal()
    {
        var tenant = await app.NewTenantAsync();
        var other = await app.NewTenantAsync();
        using var alice = app.HttpFor(tenant, WidgetsClient.Permissions);
        using var elsewhere = app.HttpFor(other, WidgetsClient.Permissions);
        using var bob = app.Http(
            new TestSession
            {
                Subject = "user-2",
                Memberships = [tenant],
                Permissions = WidgetsClient.Permissions,
            },
            tenant
        );

        using var first = await PostAsync(alice, "key-1", "Sprocket");
        using var otherTenant = await PostAsync(elsewhere, "key-1", "Cog");
        using var otherUser = await PostAsync(bob, "key-1", "Gear");

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(otherTenant.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(otherUser.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await CountAsync(tenant)).IsEqualTo(2);
        await Assert.That(await CountAsync(other)).IsEqualTo(1);
    }

    [Test]
    public async Task Key_PastItsTimeToLive_CanBeUsedAgain()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        using var first = await PostAsync(client, "key-1", "Sprocket");
        await app.ExecuteAsOwnerAsync(
            $"UPDATE platform.idempotency_keys SET expires_at = now() - interval '1 second' WHERE tenant_id = '{tenant}'"
        );

        using var second = await PostAsync(client, "key-1", "Cog");

        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(await CountAsync(tenant)).IsEqualTo(2);
    }

    [Test]
    public async Task WithoutAKey_Answers400_AndHasNoEffect()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);

        using var response = await PostAsync(client, key: null, "Sprocket");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await CodeAsync(response)).IsEqualTo("platform.request.invalid_idempotency_key");
        await Assert.That(await CountAsync(tenant)).IsEqualTo(0);
    }

    [Test]
    public async Task Key_ThatIsTooLong_Answers400()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);

        using var response = await PostAsync(client, new string('k', 256), "Sprocket");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await CodeAsync(response)).IsEqualTo("platform.request.invalid_idempotency_key");
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var field = problem.RootElement.GetProperty("errors")[0].GetProperty("field").GetString();
        await Assert.That(field).IsEqualTo("Idempotency-Key");
    }

    [Test]
    public async Task Keys_OfOneTenant_AreInvisibleToAnother()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        using var first = await PostAsync(client, "key-1", "Sprocket");

        var own = await app.ScalarAsRuntimeAsync<long>(tenant, "SELECT count(*) FROM platform.idempotency_keys");
        var foreign = await app.ScalarAsRuntimeAsync<long>(
            await app.NewTenantAsync(),
            "SELECT count(*) FROM platform.idempotency_keys"
        );
        var none = await app.ScalarAsRuntimeAsync<long>(tenant: null, "SELECT count(*) FROM platform.idempotency_keys");

        await Assert.That(own).IsEqualTo(1);
        await Assert.That(foreign).IsEqualTo(0);
        await Assert.That(none).IsEqualTo(0);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string? key, string name)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("widgets", UriKind.Relative));
        request.Content = JsonContent.Create(new { name, parts = new[] { new { name = "Bolt", quantity = 4 } } });
        if (key is not null)
            request.Headers.Add("Idempotency-Key", key);

        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, Uri path, string key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(request);
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return problem.RootElement.GetProperty("code").GetString();
    }

    private Task<long> MessagesAsync(TenantId tenant) =>
        app.ScalarAsRuntimeAsync<long>(
            tenant,
            $"SELECT count(*) FROM widgets.outbox_messages WHERE tenant_id = '{tenant}'"
        );

    private Task<long> CountAsync(TenantId tenant) =>
        app.ScalarAsRuntimeAsync<long>(tenant, "SELECT count(*) FROM widgets.widgets");
}
