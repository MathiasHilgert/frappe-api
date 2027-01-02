using Amazon.S3.Model;
using Frappe.Media.Application.Pictures.PreparePicture;
using Frappe.Media.Infrastructure.Store;
using Frappe.Platform.Messaging;
using Microsoft.Extensions.Options;

namespace Frappe.Media.IntegrationTests;

/// <summary>What the tests do with a picture, as whoever uploads it and as the module that uses it.</summary>
internal static class PictureSteps
{
    public const string Logo = "samples.logo";

    public static Task UseAsync(
        this MediaApp app,
        TenantId tenant,
        Guid picture,
        long revision,
        bool withInline = false,
        string usedAs = Logo
    ) => app.TellAsync(tenant, "media.picture.use", new UsePictureV1(picture, usedAs, revision, withInline));

    public static Task RetireAsync(this MediaApp app, TenantId tenant, Guid picture, long revision) =>
        app.TellAsync(tenant, "media.picture.retire", new RetirePictureV1(picture, Logo, revision));

    /// <summary>Sends a message of another module and waits until this one has handled it, unless it will not.</summary>
    public static async Task TellAsync(
        this MediaApp app,
        TenantId tenant,
        string type,
        object message,
        long? version = null,
        bool isHandled = true
    )
    {
        MessageEnvelope envelope = new()
        {
            Id = Guid.CreateVersion7().ToString("D"),
            Source = "frappe.samples",
            Type = $"frappe.{type}.v1",
            Time = TimeProvider.System.GetUtcNow(),
            TenantId = tenant,
            AggregateVersion = version,
            CorrelationId = Guid.CreateVersion7().ToString("N"),
        };
        await app.Broker.PublishAsync(message, envelope);
        if (!isHandled)
            return;

        await FrappeApp.WaitUntilAsync(async () => await app.IsHandledAsync(envelope.Id), $"the module handles {type}");
    }

    /// <summary>Delivers once more the message that a picture has to be prepared, with the same id.</summary>
    public static async Task PrepareAgainAsync(this MediaApp app, TenantId tenant, Guid picture, long revision)
    {
        const string subject = "frappe.media._internal.picture.prepare";
        var id = await app.ScalarAsOwnerAsync<Guid>(
            $"SELECT id FROM media.outbox_messages WHERE tenant_id = '{tenant}' AND subject = '{subject}'"
        );
        MessageEnvelope envelope = new()
        {
            Id = id.ToString("D"),
            Source = "frappe.media",
            Type = subject,
            Time = TimeProvider.System.GetUtcNow(),
            TenantId = tenant,
            CorrelationId = Guid.CreateVersion7().ToString("N"),
        };
        await app.Broker.PublishAsync(new PictureToPrepare(picture, revision), envelope);
    }

    /// <summary>Waits for what the module says of a change of whoever uses a picture.</summary>
    public static async Task<JsonElement> ToldAsync(
        this MediaApp app,
        TenantId tenant,
        Guid picture,
        long revision,
        string what
    )
    {
        JsonElement? told = null;
        await FrappeApp.WaitUntilAsync(
            async () =>
            {
                told = (await app.EventsAsync(tenant, $"frappe.media.picture.{what}.v1")).FirstOrDefault(one =>
                    one.GetProperty("pictureId").GetGuid() == picture
                    && one.GetProperty("revision").GetInt64() == revision
                );
                return told is { ValueKind: JsonValueKind.Object };
            },
            $"the picture is {what}",
            TimeSpan.FromSeconds(30)
        );
        return told!.Value;
    }

    /// <summary>A picture everybody sees, and what the module said of it.</summary>
    public static async Task<(Guid Id, JsonElement Told)> ReadyAsync(this MediaApp app, TenantId tenant)
    {
        var picture = await app.UploadPictureAsync(tenant);
        await app.UseAsync(tenant, picture, revision: 1);
        return (picture, await app.ToldAsync(tenant, picture, revision: 1, "ready"));
    }

    public static async Task<IReadOnlyList<JsonElement>> EventsAsync(this MediaApp app, TenantId tenant, string subject)
    {
        var all = await app.ScalarAsOwnerAsync<string>(
            $"SELECT coalesce(json_agg(payload::json), '[]')::text FROM media.outbox_messages WHERE tenant_id = '{tenant}' AND subject = '{subject}'"
        );
        return [.. JsonElement.Parse(all!).EnumerateArray()];
    }

    /// <summary>What anybody gets at the address of a picture.</summary>
    public static async Task<HttpResponseMessage> SeeAsync(JsonElement told, string size = "largeUrl") =>
        await Outside.GetAsync(new Uri(told.GetProperty(size).GetString()!));

    public static async Task<bool> IsSeenAsync(JsonElement told)
    {
        using var large = await SeeAsync(told);
        using var small = await SeeAsync(told, "smallUrl");
        return large.IsSuccessStatusCode && small.IsSuccessStatusCode;
    }

    public static Task<string?> StateAsync(this MediaApp app, TenantId tenant, Guid picture) =>
        app.ScalarAsRuntimeAsync<string>(tenant, $"SELECT state FROM media.pictures WHERE id = '{picture}'");

    /// <summary>Delivers now a message that the stream holds for later, and waits until it is handled.</summary>
    public static async Task DeliverAsync(this MediaApp app, TenantId tenant, string subject)
    {
        var id = Guid.Empty;
        await FrappeApp.WaitUntilAsync(
            async () =>
            {
                id = await app.ScalarAsOwnerAsync<Guid>(
                    $"SELECT id FROM media.outbox_messages WHERE tenant_id = '{tenant}' AND subject = 'frappe.media._internal.{subject}' AND published_at IS NOT NULL ORDER BY id DESC LIMIT 1"
                );
                return id != Guid.Empty;
            },
            "the stream holds the message"
        );
        await app.Broker.DeliverNowAsync("media", id);
        await FrappeApp.WaitUntilAsync(async () => await app.IsHandledAsync($"{id:D}"), "the message is handled");
    }

    /// <summary>Every file of a picture, in private and in public.</summary>
    public static async Task<IReadOnlyList<string>> FilesAsync(this MediaApp app, TenantId tenant, Guid picture)
    {
        var options = app.Services.GetRequiredService<IOptions<StoreOptions>>().Value;
        var store = app.Services.GetRequiredService<StoreClients>().Store;
        List<string> found = [];
        foreach (var bucket in new[] { options.PrivateBucket, options.PublicBucket })
        {
            var files = await store.ListObjectsV2Async(
                new ListObjectsV2Request { BucketName = bucket, Prefix = $"{tenant}/{picture:D}/" }
            );
            found.AddRange((files.S3Objects ?? []).Select(file => $"{bucket}/{file.Key}"));
        }

        return found;
    }

    private static async Task<bool> IsHandledAsync(this MediaApp app, string message) =>
        await app.ScalarAsOwnerAsync<long>($"SELECT count(*) FROM media.inbox_messages WHERE message_id = '{message}'")
        > 0;
}
