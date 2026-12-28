using System.Net;
using System.Text.Json;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// An endpoint that opted in with <c>WithIfMatch()</c> changes only the version the caller has seen, and one with
/// <c>RequireIfMatch()</c> changes nothing for a caller who does not say which one that is.
/// </summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class IfMatchTests(WidgetsApp app)
{
    private static readonly object Sprocket = new
    {
        name = "Sprocket",
        parts = new[] { new { name = "Bolt", quantity = 4 } },
    };

    [Test]
    public async Task IfMatch_WithTheCurrentVersion_Changes_AndTheVersionMovesOn()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        var (location, etag) = await CreateAsync(client);

        using var archived = await ArchiveAsync(client, location, etag);

        var (status, after) = await ReadAsync(client, location);
        await Assert.That(archived.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(status).IsEqualTo("archived");
        await Assert.That(after).IsNotEqualTo(etag);
    }

    [Test]
    public async Task IfMatch_WithAStaleVersion_Answers412_AndChangesNothing()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        var (location, etag) = await CreateAsync(client);

        using var archived = await ArchiveAsync(client, location, "\"41\"");

        using var problem = JsonDocument.Parse(await archived.Content.ReadAsStringAsync());
        var (status, after) = await ReadAsync(client, location);
        await Assert.That(archived.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);
        await Assert
            .That(problem.RootElement.GetProperty("code").GetString())
            .IsEqualTo("platform.request.precondition_failed");
        await Assert.That(status).IsEqualTo("active");
        await Assert.That(after).IsEqualTo(etag);
    }

    [Test]
    public async Task IfMatch_ThatIsNotAnETag_Answers400()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        var (location, _) = await CreateAsync(client);

        using var archived = await ArchiveAsync(client, location, "\"latest\"");

        using var problem = JsonDocument.Parse(await archived.Content.ReadAsStringAsync());
        await Assert.That(archived.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(problem.RootElement.GetProperty("code").GetString())
            .IsEqualTo("platform.request.invalid_if_match");
        await Assert
            .That(problem.RootElement.GetProperty("errors")[0].GetProperty("field").GetString())
            .IsEqualTo("If-Match");
    }

    [Test]
    public async Task WithoutIfMatch_TheChangeIsMade_AndAStateThatDoesNotAllowItAnswers409()
    {
        using var client = app.HttpFor(await app.NewTenantAsync(), WidgetsClient.Permissions);
        var (location, _) = await CreateAsync(client);

        using var first = await ArchiveAsync(client, location, etag: null);
        using var second = await ArchiveAsync(client, location, etag: null);

        using var problem = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(problem.RootElement.GetProperty("code").GetString()).IsEqualTo("widgets.widget.not_active");
    }

    [Test]
    public async Task WithoutTheIfMatchThatIsRequired_Answers428_AndNobodyLosesTheirWork()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        var id = await DescribeAsync(client, tenant);
        using var first = await client.WriteTranslationAsync(id, "en", "Moves a chain");

        using var blind = await client.WriteTranslationAsync(id, "en", "Oops", seen: null);
        using var original = await client.DescribeAsync(id, "Oops", "manual", seen: null);

        using var problem = JsonDocument.Parse(await blind.Content.ReadAsStringAsync());
        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(original.StatusCode).IsEqualTo(HttpStatusCode.PreconditionRequired);
        await Assert.That(blind.StatusCode).IsEqualTo(HttpStatusCode.PreconditionRequired);
        await Assert
            .That(problem.RootElement.GetProperty("code").GetString())
            .IsEqualTo("platform.request.precondition_required");
        await Assert.That(await DescriptionAsync(client, id)).Contains("Moves a chain").And.DoesNotContain("Oops");
    }

    [Test]
    public async Task WhoeverHasNoSession_IsToldThat_AndNotThatTheirVersionIsMissing()
    {
        using var client = app.Http(tenant: await app.NewTenantAsync());

        using var described = await client.DescribeAsync(WidgetId.New(), "Oops", "manual", seen: null);

        await Assert.That(described.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task TwoWhoSawTheSameText_AreNotBothHeard()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);
        var id = await DescribeAsync(client, tenant);
        using var read = await client.GetAsync(new Uri($"widgets/{id.Value}", UriKind.Relative));

        using var first = await client.WriteTranslationAsync(id, "en", "Moves a chain", read.Headers.ETag);
        using var second = await client.WriteTranslationAsync(id, "en", "Oops", read.Headers.ETag);

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);
        await Assert.That(await DescriptionAsync(client, id)).Contains("Moves a chain").And.DoesNotContain("Oops");
    }

    [Test]
    public async Task ConcurrentChange_ThatSurfacesWhenTheUnitOfWorkIsSaved_Answers409_AndChangesNothing()
    {
        var tenant = await app.NewTenantAsync();
        using var client = app.HttpFor(tenant, WidgetsClient.Permissions);

        // The first request has seen that its name is free and waits; the second takes the name and commits.
        app.Gate.HoldNext(tenant);
#pragma warning disable CA2025 // The request is awaited below, before its client is disposed.
        var held = client.PostOnceAsync("widgets", Sprocket);
#pragma warning restore CA2025
        await app.Gate.Reached(tenant);
        using var winner = await client.PostOnceAsync("widgets", Sprocket);
        app.Gate.Release(tenant);
        using var loser = await held;

        using var problem = JsonDocument.Parse(await loser.Content.ReadAsStringAsync());
        await Assert.That(winner.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(loser.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(problem.RootElement.GetProperty("code").GetString()).IsEqualTo("widgets.widget.name_taken");
        await Assert
            .That(await app.ScalarAsRuntimeAsync<long>(tenant, "SELECT count(*) FROM widgets.widgets"))
            .IsEqualTo(1);
    }

    private static Task<string> DescriptionAsync(HttpClient client, WidgetId id) =>
        client.GetStringAsync(new Uri($"widgets/{id.Value}/description", UriKind.Relative));

    private static async Task<(Uri Location, string ETag)> CreateAsync(HttpClient client)
    {
        using var created = await client.PostOnceAsync("widgets", Sprocket);
        created.EnsureSuccessStatusCode();
        using var read = await client.GetAsync(created.Headers.Location);
        return (created.Headers.Location!, read.Headers.ETag!.Tag);
    }

    private static async Task<(string Status, string ETag)> ReadAsync(HttpClient client, Uri location)
    {
        using var read = await client.GetAsync(location);
        using var widget = JsonDocument.Parse(await read.Content.ReadAsStringAsync());
        return (widget.RootElement.GetProperty("status").GetString()!, read.Headers.ETag!.Tag);
    }

    private static async Task<HttpResponseMessage> ArchiveAsync(HttpClient client, Uri location, string? etag)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri($"{location.OriginalString}/archival", UriKind.Relative)
        );
        if (etag is not null)
            request.Headers.TryAddWithoutValidation("If-Match", etag);

        return await client.SendAsync(request);
    }

    private async Task<WidgetId> DescribeAsync(HttpClient client, TenantId tenant)
    {
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();
        using var described = await client.DescribeAsync(id, "Mueve una cadena", "manual");
        described.EnsureSuccessStatusCode();
        return id;
    }
}
