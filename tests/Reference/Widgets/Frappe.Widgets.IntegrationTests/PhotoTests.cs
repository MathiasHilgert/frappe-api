using System.Net;
using System.Text.Json;
using Frappe.Widgets.Application.Photos;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A module takes a picture from Media: the person uploads it there, and the two modules talk by messages.</summary>
[ClassDataSource<WidgetsApp>(Shared = SharedType.PerTestSession)]
public sealed class PhotoTests(WidgetsApp app)
{
    [Test]
    public async Task PhotoThatIsChosen_IsSeenByAnybody_OnceItIsReady()
    {
        var (tenant, id, api) = await PhotographerAsync();
        using var _ = api;
        var picture = await app.UploadPictureAsync(tenant);

        using var chosen = await ChooseAsync(api, id, picture);
        using var preparing = await SeeAsync(api, id);
        var photo = await ReadyAsync(api, id, picture);
        using var large = await Outside.GetAsync(new Uri(photo.GetProperty("largeUrl").GetString()!));

        await Assert.That(chosen.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(preparing.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await large.Content.ReadAsStringAsync()).IsEqualTo("a cup of coffee at 512");
    }

    [Test]
    public async Task AnotherPhoto_TakesItsPlace_AndMediaLearnsThatNobodyUsesTheOneBefore()
    {
        var (tenant, id, api) = await PhotographerAsync();
        using var _ = api;
        var first = await app.UploadPictureAsync(tenant);
        var second = await app.UploadPictureAsync(tenant, "a cup of tea");
        await ChosenAsync(api, id, first);

        await ChosenAsync(api, id, second);

        await FrappeApp.WaitUntilAsync(
            async () => await StateAsync(tenant, first) is "retired",
            "Media learns of the one before"
        );
        await Assert.That(await StateAsync(tenant, second)).IsEqualTo("ready");
    }

    [Test]
    public async Task FileThatIsNoPicture_LeavesThePhotoBefore()
    {
        var (tenant, id, api) = await PhotographerAsync();
        using var _ = api;
        var first = await app.UploadPictureAsync(tenant);
        var second = await app.UploadPictureAsync(tenant, "this is not a picture");
        await ChosenAsync(api, id, first);

        using var chosen = await ChooseAsync(api, id, second);
        var photo = await ReadyAsync(api, id, first);

        await Assert.That(chosen.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(photo.GetProperty("smallUrl").GetString()).Contains($"{first:D}");
        await Assert.That(await StateAsync(tenant, second)).IsEqualTo("refused");
    }

    [Test]
    public async Task PhotoChosenBeforeTheLastWasReady_IsTheOneThatIsSeen()
    {
        var (tenant, id, api) = await PhotographerAsync();
        using var _ = api;
        var first = await app.UploadPictureAsync(tenant);
        var second = await app.UploadPictureAsync(tenant, "a cup of tea");
        app.Pictures.Down(first);

        using var early = await ChooseAsync(api, id, first);
        await ChosenAsync(api, id, second);

        await FrappeApp.WaitUntilAsync(
            async () => await StateAsync(tenant, first) is "retired",
            "Media learns that nobody waits for the first"
        );
    }

    /// <summary>It was never left, so nobody prepares it again: if that failed, a photo that is seen would be deleted.</summary>
    [Test]
    public async Task PhotoThatIsSeen_ChosenAgain_IsNotPreparedAgain_AndTheOtherIsLeft()
    {
        var (tenant, id, api) = await PhotographerAsync();
        using var _ = api;
        var first = await app.UploadPictureAsync(tenant);
        var second = await app.UploadPictureAsync(tenant, "a cup of tea");
        await ChosenAsync(api, id, first);
        app.Pictures.Down(second);
        using var other = await ChooseAsync(api, id, second);

        await ChosenAsync(api, id, first);

        await FrappeApp.WaitUntilAsync(
            async () => await StateAsync(tenant, second) is "retired",
            "Media learns that nobody waits for the second"
        );
        await Assert.That(await StateAsync(tenant, first)).IsEqualTo("ready");
        await Assert.That(app.Pictures.AskedOf(first)).IsEqualTo(1);
    }

    /// <summary>A picture is of the first one that used it: what each of them does with it never mixes.</summary>
    [Test]
    public async Task PictureOfAnotherWidget_IsNotShared()
    {
        var (tenant, id, api) = await PhotographerAsync();
        using var _ = api;
        var other = await app.WidgetsClientFor(tenant).AssembleAsync("Cog");
        var picture = await app.UploadPictureAsync(tenant);
        await ChosenAsync(api, id, picture);

        using var chosen = await ChooseAsync(api, other, picture);
        await FrappeApp.WaitUntilAsync(
            async () =>
            {
                using var gone = await SeeAsync(api, other);
                return gone.StatusCode is HttpStatusCode.NotFound;
            },
            "the other widget learns that it is not to be had"
        );

        await Assert.That(await StateAsync(tenant, picture)).IsEqualTo("ready");
    }

    [Test]
    public async Task Photo_IsRefusedWhileTheFeatureIsOff()
    {
        var tenant = await app.NewTenantAsync();
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();
        using var api = app.HttpFor(tenant, WidgetsClient.Permissions);

        using var off = await ChooseAsync(api, id, Guid.CreateVersion7());

        await Assert.That(await CodeAsync(off)).IsEqualTo(WidgetErrors.PhotosOffCode);
    }

    [Test]
    public async Task PhotoThatIsSeen_SaysWhoSawIt_BeforeItIsGiven()
    {
        var (tenant, id, api) = await PhotographerAsync();
        using var disposing = api;
        using var nothing = await SeeAsync(api, id);
        using var chosen = await ChooseAsync(api, id, Guid.CreateVersion7());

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
        using var chosen = await ChooseAsync(api, id, Guid.CreateVersion7());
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
        await Assert.That(await refused.Content.ReadAsStringAsync()).DoesNotContain("isPreparing");
        await Assert.That(await SightsAsync(tenant)).IsNull();
    }

    private static Task<HttpResponseMessage> SeeAsync(HttpClient api, WidgetId id) =>
        api.GetAsync(new Uri($"widgets/{id.Value}/photo", UriKind.Relative));

    private static Task<HttpResponseMessage> ChooseAsync(HttpClient api, WidgetId id, Guid picture) =>
        api.PutAsJsonAsync(new Uri($"widgets/{id.Value}/photo", UriKind.Relative), new { pictureId = picture });

    /// <summary>Waits until a picture is the one that is seen and no other is being prepared.</summary>
    private static async Task<JsonElement> ReadyAsync(HttpClient api, WidgetId id, Guid picture)
    {
        JsonElement photo = default;
        await FrappeApp.WaitUntilAsync(
            async () =>
            {
                photo = await api.GetFromJsonAsync<JsonElement>(new Uri($"widgets/{id.Value}/photo", UriKind.Relative));
                return !photo.GetProperty("isPreparing").GetBoolean()
                    && photo.GetProperty("largeUrl").GetString()!.Contains($"{picture:D}", StringComparison.Ordinal);
            },
            "the photo is seen",
            TimeSpan.FromSeconds(30)
        );
        return photo;
    }

    private static async Task ChosenAsync(HttpClient api, WidgetId id, Guid picture)
    {
        using var chosen = await ChooseAsync(api, id, picture);
        chosen.EnsureSuccessStatusCode();
        await ReadyAsync(api, id, picture);
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("code").GetString();
    }

    private Task<string?> StateAsync(TenantId tenant, Guid picture) =>
        app.ScalarAsOwnerAsync<string>(
            $"SELECT state FROM media.pictures WHERE tenant_id = '{tenant}' AND id = '{picture}'"
        );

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
        await app.SetFeatureAsync(tenant, WidgetPhotos.Feature.Name);
        var id = await app.WidgetsClientFor(tenant).AssembleAsync();
        return (tenant, id, app.HttpFor(tenant, WidgetsClient.Permissions));
    }
}
