using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Blobs;
using Frappe.Widgets.Application.Photos;
using Frappe.Widgets.Application.Photos.GetPhoto;
using Frappe.Widgets.Application.Photos.RequestPhotoUpload;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A client and the store talk to each other; the Api only signs.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class BlobTests(WidgetsApp app)
{
    private static readonly byte[] Photo = [1, 2, 3, 4, 5];

    [Test]
    public async Task Photo_GoesStraightToTheStoreAndBack()
    {
        var (tenant, id, api) = await PhotographerAsync();
        using var _ = api;
        var upload = await RequestAsync(api, id);

        using var early = await api.PutAsync(
            new Uri($"widgets/{id.Value}/photo/{upload.PhotoId}", UriKind.Relative),
            null
        );
        using var uploaded = await PutAsync(upload, Photo);
        using var attached = await api.PutAsync(
            new Uri($"widgets/{id.Value}/photo/{upload.PhotoId}", UriKind.Relative),
            null
        );
        var found = await api.GetFromJsonAsync<PhotoResponse>(new Uri($"widgets/{id.Value}/photo", UriKind.Relative));
        using var store = Browser();
        using var downloaded = await store.GetAsync(found!.Url);

        await Assert.That(early.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(uploaded.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(attached.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await downloaded.Content.ReadAsByteArrayAsync()).IsEquivalentTo(Photo);
        await Assert.That(downloaded.Content.Headers.ContentDisposition?.DispositionType).IsEqualTo("attachment");
        await Assert
            .That(upload.Url.AbsolutePath)
            .IsEqualTo($"/frappe/tenants/{tenant}/widgets/photos/{id.Value}/{upload.PhotoId}");
    }

    [Test]
    public async Task PhotoThatIsSeen_SaysWhoSawIt_BeforeItIsGiven()
    {
        var (tenant, id, api) = await PhotographerAsync();
        using var disposing = api;
        using var nothing = await SeeAsync(api, id);
        await AttachAsync(api, id);

        using var seen = await SeeAsync(api, id);

        await Assert.That(nothing.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(seen.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await SightsAsync(tenant))
            .IsEqualTo($"activity|read|success|person|user-1|widgets.widget|{id.Value}");
    }

    [Test]
    public async Task PhotoNobodyCouldSayWhoSaw_IsNotGiven()
    {
        var (tenant, id, api) = await PhotographerAsync();
        using var disposing = api;
        await AttachAsync(api, id);
        // PostgreSQL takes no text with a zero in it, and only the audit writes the session.
        TestSession unwritable = new()
        {
            Memberships = [tenant],
            Permissions = WidgetsClient.Permissions,
            SessionId = "session\0",
        };
        using var unseen = app.Http(unwritable, tenant);

        using var refused = await SeeAsync(unseen, id);

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.ServiceUnavailable);
        await Assert.That(refused.Headers.RetryAfter).IsNotNull();
        await Assert.That(await CodeAsync(refused)).IsEqualTo(PlatformErrors.DependencyUnavailableCode);
        await Assert.That(await refused.Content.ReadAsStringAsync()).DoesNotContain("photos");
        await Assert.That(await SightsAsync(tenant)).IsNull();
    }

    [Test]
    public async Task Upload_IsForOneFileOfThatTypeAndSize_Once()
    {
        var (_, id, api) = await PhotographerAsync();
        using var disposing = api;
        var upload = await RequestAsync(api, id);

        using var bigger = await PutAsync(upload, [.. Photo, 6]);
        using var page = await PutAsync(upload, Photo, "text/html");
        using var first = await PutAsync(upload, Photo);
        using var replaced = await PutAsync(upload, [5, 4, 3, 2, 1]);
        var unguarded = upload
            .Headers.Where(header => header.Key is not "If-None-Match")
            .ToDictionary(StringComparer.Ordinal);
        using var forced = await PutAsync(upload with { Headers = unguarded }, [5, 4, 3, 2, 1]);

        await Assert.That(bigger.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(page.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(replaced.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);
        await Assert.That(forced.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task SignedAddress_OpensNothingElse()
    {
        var (tenant, id, api) = await PhotographerAsync();
        using var disposing = api;
        var upload = await RequestAsync(api, id);
        using var uploaded = await PutAsync(upload, Photo);
        var other = await app.NewTenantAsync();

        using var store = Browser();
        var moved = upload.Url.AbsoluteUri.Replace(tenant.ToString(), other.ToString(), StringComparison.Ordinal);
        using var elsewhere = await PutAsync(upload with { Url = new Uri(moved) }, Photo);
        using var unsigned = await store.GetAsync(new Uri(upload.Url.GetLeftPart(UriPartial.Path)));

        await Assert.That(elsewhere.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(unsigned.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Blob_BelongsToItsTenant_AndCanBeDeletedTwice()
    {
        var (tenant, id, api) = await PhotographerAsync();
        using var disposing = api;
        var upload = await RequestAsync(api, id);
        using var uploaded = await PutAsync(upload, Photo);
        var name = WidgetPhotos.NameOf(id, new PhotoId(upload.PhotoId));

        await Assert.That(await FindAsync(tenant, name)).IsEqualTo(new BlobInfo(Photo.Length, "image/png"));
        await Assert.That(await FindAsync(await app.NewTenantAsync(), name)).IsNull();

        await DeleteAsync(tenant, name);
        await DeleteAsync(tenant, name);

        await Assert.That(await FindAsync(tenant, name)).IsNull();
    }

    [Test]
    public async Task Upload_IsRefusedWhileTheFeatureIsOff_AndForAFileThatIsNoPhoto()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();
        using var api = app.HttpFor(tenant, WidgetsClient.Permissions);

        using var off = await RequestRawAsync(api, id, "image/png", Photo.Length);
        using var page = await RequestRawAsync(api, id, "text/html", Photo.Length);
        using var huge = await RequestRawAsync(api, id, "image/png", PhotoFormat.MaxLength + 1);

        await Assert.That(await CodeAsync(off)).IsEqualTo(WidgetErrors.PhotoUploadsOffCode);
        await Assert.That(page.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(huge.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    private static Task<HttpResponseMessage> SeeAsync(HttpClient api, WidgetId id) =>
        api.GetAsync(new Uri($"widgets/{id.Value}/photo", UriKind.Relative));

    private static Task<HttpResponseMessage> RequestRawAsync(HttpClient api, WidgetId id, string type, long length) =>
        api.PostAsJsonAsync(
            new Uri($"widgets/{id.Value}/photo-uploads", UriKind.Relative),
            new { contentType = type, length }
        );

    private static async Task<PhotoUploadResponse> RequestAsync(HttpClient api, WidgetId id)
    {
        using var response = await RequestRawAsync(api, id, "image/png", Photo.Length);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PhotoUploadResponse>())!;
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("code").GetString();
    }

    /// <summary>Uploads as a client does: exactly the headers it was given.</summary>
    private async Task<HttpResponseMessage> PutAsync(PhotoUploadResponse upload, byte[] body, string? type = null)
    {
        using var store = Browser();
        using var request = new HttpRequestMessage(HttpMethod.Put, upload.Url);
        request.Content = new ByteArrayContent(body);
        foreach (var (name, value) in upload.Headers)
        {
            if (string.Equals(name, "Content-Type", StringComparison.Ordinal))
                request.Content.Headers.ContentType = new MediaTypeHeaderValue(type ?? value);
            else if (!string.Equals(name, "Content-Length", StringComparison.Ordinal))
                request.Headers.TryAddWithoutValidation(name, value);
        }

        return await store.SendAsync(request);
    }

    /// <summary>A client with no session: to the store, the signed address is everything.</summary>
    private HttpClient Browser() => app.Services.GetRequiredService<IHttpClientFactory>().CreateClient("browser");

    private async Task AttachAsync(HttpClient api, WidgetId id)
    {
        var upload = await RequestAsync(api, id);
        using var uploaded = await PutAsync(upload, Photo);
        using var attached = await api.PutAsync(
            new Uri($"widgets/{id.Value}/photo/{upload.PhotoId}", UriKind.Relative),
            content: null
        );
        attached.EnsureSuccessStatusCode();
    }

    /// <summary>What the audit says of who saw a photo.</summary>
    private Task<string?> SightsAsync(TenantId tenant) =>
        app.ScalarAsAuditorAsync<string>(
            $"""
            SELECT string_agg(concat_ws('|', entry.stream, kind, result, actor_type, actor_id, target.type, target.id, target.change), ',')
            FROM platform.audit_entries AS entry JOIN platform.audit_targets AS target ON target.entry_id = entry.id
            WHERE entry.tenant_id = '{tenant}' AND action = 'widgets.get_photo'
            """
        );

    private async Task<(TenantId Tenant, WidgetId Id, HttpClient Api)> PhotographerAsync()
    {
        var tenant = await app.NewTenantAsync();
        await app.SetFeatureAsync(tenant, WidgetPhotos.Uploads.Name);
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();
        return (tenant, id, app.HttpFor(tenant, WidgetsClient.Permissions));
    }

    private async Task<BlobInfo?> FindAsync(TenantId tenant, BlobName name)
    {
        BlobInfo? found = null;
        await app.WidgetsClientFor(tenant)
            .ReadAsync(
                async (services, token) =>
                {
                    found = await services.GetRequiredService<IBlobStore>().FindAsync(name, token);
                    return Result.Success;
                }
            );
        return found;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Frappe",
        "FRAPPE1006:Side effect outside an external-effect handler",
        Justification = "The test is about the store itself; there is no handler and nothing to roll back."
    )]
    private async Task DeleteAsync(TenantId tenant, BlobName name)
    {
        var outcome = await app.WidgetsClientFor(tenant)
            .ReadAsync(
                async (services, token) =>
                {
                    await services.GetRequiredService<IBlobStore>().DeleteAsync(name, token);
                    return Result.Success;
                }
            );
        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
    }
}
