using Frappe.Media.Infrastructure;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Caching;

namespace Frappe.Media.IntegrationTests.Pictures;

/// <summary>The one door the pictures come in by.</summary>
[ClassDataSource<MediaApp>(Shared = SharedType.PerTestSession)]
public sealed class RequestPictureTests(MediaApp app)
{
    [Test]
    public async Task File_GoesStraightToTheStore_AndOnlyOnce()
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.RequestPictureAsync(tenant, "a cup of coffee");

        using var kept = await PictureUploads.SendAsync(picture, "a cup of coffee");
        using var again = await PictureUploads.SendAsync(picture, "a cup of tea!!!");

        await Assert.That(kept.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.PreconditionFailed);
    }

    [Test]
    public async Task FileOfAnotherTypeOrSize_IsNotTaken()
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.RequestPictureAsync(tenant, "a cup of coffee");

        using var type = await PictureUploads.SendAsync(picture, "a cup of coffee", "text/html");
        using var size = await PictureUploads.SendAsync(picture, "a cup of coffee and a croissant");

        await Assert.That(type.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(size.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task WhatIsUploaded_IsSeenByNobody_WithoutASignature()
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.RequestPictureAsync(tenant, "a cup of coffee");
        using var kept = await PictureUploads.SendAsync(picture, "a cup of coffee");

        var bare = new UriBuilder(picture.GetProperty("uploadUrl").GetString()!) { Query = string.Empty }.Uri;
        using var seen = await Outside.GetAsync(bare);

        await Assert.That(kept.IsSuccessStatusCode).IsTrue();
        await Assert.That(seen.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    [Arguments("image/gif", 10L, "contentType", "media.picture.unsupported_type")]
    [Arguments("image/svg+xml", 10L, "contentType", "media.picture.unsupported_type")]
    [Arguments("image/png", 0L, "length", "media.picture.length_out_of_range")]
    [Arguments("image/png", 10_000_001L, "length", "media.picture.length_out_of_range")]
    public async Task WhatIsNoPicture_IsRefusedBeforeItIsUploaded(
        string contentType,
        long length,
        string field,
        string code
    )
    {
        var tenant = await app.NewTenantAsync();

        using var response = await app.AskForUploadAsync(tenant, new { contentType, length });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var error = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("errors")
            .EnumerateArray()
            .Single();
        await Assert.That(error.GetProperty("field").GetString()).IsEqualTo(field);
        await Assert.That(error.GetProperty("code").GetString()).IsEqualTo(code);
    }

    [Test]
    public async Task EverythingThatIsWrong_IsToldAtOnce()
    {
        var tenant = await app.NewTenantAsync();

        using var response = await app.AskForUploadAsync(tenant, new { contentType = "image/gif", length = 0 });

        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").EnumerateArray();
        await Assert
            .That(errors.Select(error => error.GetProperty("field").GetString()!))
            .IsEquivalentTo(["contentType", "length"]);
    }

    [Test]
    public async Task RequestThatIsRepeated_IsTheSamePicture()
    {
        var tenant = await app.NewTenantAsync();
        var body = new { contentType = "image/png", length = 10 };

        using var first = await app.AskForUploadAsync(tenant, body, "one-key");
        using var second = await app.AskForUploadAsync(tenant, body, "one-key");

        var id = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await Assert
            .That((await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid())
            .IsEqualTo(id);
        await Assert
            .That(await app.ScalarAsRuntimeAsync<long>(tenant, "SELECT count(*) FROM media.pictures"))
            .IsEqualTo(1);
    }

    [Test]
    public async Task WhoeverAsksForManyAndUsesNone_WaitsUntilTheyAreForgotten()
    {
        var (full, other) = (await app.NewTenantAsync(), await app.NewTenantAsync());
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO media.pictures
              (id, tenant_id, state, revision, wants_inline, has_copies, goes_at, version, created_at, created_by, modified_at, modified_by)
            SELECT gen_random_uuid(), '{full}', 'requested', 0, false, false, now() + interval '1 day', 1, now(), 'x', now(), 'x'
            FROM generate_series(1, 50)
            """
        );

        using var refused = await app.AskForUploadAsync(full, new { contentType = "image/png", length = 10 });
        using var taken = await app.AskForUploadAsync(other, new { contentType = "image/png", length = 10 });

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(await refused.Content.ReadAsStringAsync()).Contains("media.picture.too_many_waiting");
        await Assert.That(taken.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    /// <summary>Also the ones that were used: each one is room in the store and work for whoever prepares them.</summary>
    [Test]
    public async Task WhoeverAskedForManyToday_WaitsForTomorrow()
    {
        var (full, other) = (await app.NewTenantAsync(), await app.NewTenantAsync());
        var allowance = new PictureAllowance(app.Services.GetRequiredService<ISharedWindows>(), PrincipalOf(full));
        for (var taken = 0; taken < PictureAllowance.MostADay; taken++)
            await Assert.That(await allowance.TakeAsync(CancellationToken.None)).IsNull();

        using var refused = await app.AskForUploadAsync(full, new { contentType = "image/png", length = 10 });
        using var given = await app.AskForUploadAsync(other, new { contentType = "image/png", length = 10 });

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(refused.Headers.RetryAfter).IsNotNull();
        await Assert.That(await refused.Content.ReadAsStringAsync()).Contains("media.picture.too_many_today");
        await Assert.That(given.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    private static TestPrincipal PrincipalOf(TenantId tenant) =>
        new(PrincipalKind.System, "test", tenant, new HashSet<string>(StringComparer.Ordinal));
}
