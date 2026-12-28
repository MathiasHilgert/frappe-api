using System.Text;

namespace Frappe.Media.IntegrationTests.Pictures;

/// <summary>What a module gets for a picture it uses.</summary>
[ClassDataSource<MediaApp>(Shared = SharedType.PerTestSession)]
public sealed class UsePictureTests(MediaApp app)
{
    [Test]
    public async Task PictureAModuleUses_IsSeenByAnybody_InTwoSizes()
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.UploadPictureAsync(tenant);

        await app.UseAsync(tenant, picture, revision: 4);

        var told = await app.ToldAsync(tenant, picture, revision: 4, "ready");
        await Assert.That(told.GetProperty("usedAs").GetString()).IsEqualTo(PictureSteps.Logo);
        await Assert
            .That(told.TryGetProperty("inlinePng", out var none) && none.ValueKind is not JsonValueKind.Null)
            .IsFalse();
        using var large = await PictureSteps.SeeAsync(told);
        using var small = await PictureSteps.SeeAsync(told, "smallUrl");
        await Assert.That(await large.Content.ReadAsStringAsync()).IsEqualTo("a cup of coffee at 512");
        await Assert.That(await small.Content.ReadAsStringAsync()).IsEqualTo("a cup of coffee at 128");
        await Assert.That(large.Content.Headers.ContentType!.MediaType).IsEqualTo("image/webp");
        await Assert.That($"{large.Headers.CacheControl}").IsEqualTo("public, max-age=3600");
    }

    [Test]
    public async Task ModuleThatWritesMails_GetsASmallPictureToo()
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.UploadPictureAsync(tenant);

        await app.UseAsync(tenant, picture, revision: 1, withInline: true);

        var told = await app.ToldAsync(tenant, picture, revision: 1, "ready");
        var inline = Convert.FromBase64String(told.GetProperty("inlinePng").GetString()!);
        await Assert.That(Encoding.UTF8.GetString(inline)).IsEqualTo("a cup of coffee at 128");
    }

    [Test]
    public async Task PictureNobodyUploaded_IsMissing_AndDoesNotServeAnyMore()
    {
        var tenant = await app.NewTenantAsync();
        var picture = (await app.RequestPictureAsync(tenant, "a cup of coffee")).GetProperty("id").GetGuid();

        await app.UseAsync(tenant, picture, revision: 1);

        var told = await app.ToldAsync(tenant, picture, revision: 1, "refused");
        await Assert.That(told.GetProperty("reason").GetString()).IsEqualTo("missing");
        await Assert.That(await app.StateAsync(tenant, picture)).IsEqualTo("refused");
    }

    [Test]
    public async Task FileThatIsNoPicture_IsRefused_AndRefusedAgainWithoutAskingAnybody()
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.UploadPictureAsync(tenant, "not a picture");

        await app.UseAsync(tenant, picture, revision: 1);
        var told = await app.ToldAsync(tenant, picture, revision: 1, "refused");
        await app.UseAsync(tenant, picture, revision: 2);
        var again = await app.ToldAsync(tenant, picture, revision: 2, "refused");

        await Assert.That(told.GetProperty("reason").GetString()).IsEqualTo("not_a_picture");
        await Assert.That(again.GetProperty("reason").GetString()).IsEqualTo("not_a_picture");
        await Assert.That(app.Worker.AskedOf(picture)).IsEqualTo(1);
    }

    /// <summary>Whoever guesses the id of a picture of another business learns nothing, and gets nothing.</summary>
    [Test]
    public async Task PictureOfAnotherBusiness_IsMissing()
    {
        var (owner, other) = (await app.NewTenantAsync(), await app.NewTenantAsync());
        var picture = await app.UploadPictureAsync(owner);

        await app.UseAsync(other, picture, revision: 1);

        var told = await app.ToldAsync(other, picture, revision: 1, "refused");
        await Assert.That(told.GetProperty("reason").GetString()).IsEqualTo("missing");
        await Assert.That(app.Worker.AskedOf(picture)).IsEqualTo(0);
        await Assert.That(await app.StateAsync(owner, picture)).IsEqualTo("requested");
    }

    [Test]
    public async Task PictureOfAnotherUse_IsMissing()
    {
        var tenant = await app.NewTenantAsync();
        var (picture, _) = await app.ReadyAsync(tenant);

        await app.UseAsync(tenant, picture, revision: 2, usedAs: "samples.cover");

        var told = await app.ToldAsync(tenant, picture, revision: 2, "refused");
        await Assert.That(told.GetProperty("reason").GetString()).IsEqualTo("missing");
        await Assert.That(await app.StateAsync(tenant, picture)).IsEqualTo("ready");
    }

    [Test]
    public async Task MessagesThatArriveInAnotherOrder_EndInTheLastOne()
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.UploadPictureAsync(tenant);

        await app.RetireAsync(tenant, picture, revision: 2);
        await app.UseAsync(tenant, picture, revision: 1);

        await Assert.That(await app.StateAsync(tenant, picture)).IsEqualTo("retired");
        await Assert.That(app.Worker.AskedOf(picture)).IsEqualTo(0);
    }

    /// <summary>The old logo stays in the mails that were sent: it goes a month later.</summary>
    [Test]
    public async Task PictureThatIsTakenAway_IsStillSeen_AndMayBeUsedAgain()
    {
        var tenant = await app.NewTenantAsync();
        var (picture, told) = await app.ReadyAsync(tenant);

        await app.RetireAsync(tenant, picture, revision: 2);
        var isSeen = await PictureSteps.IsSeenAsync(told);
        await app.UseAsync(tenant, picture, revision: 3);
        await app.ToldAsync(tenant, picture, revision: 3, "ready");

        await Assert.That(isSeen).IsTrue();
        await Assert.That(await app.StateAsync(tenant, picture)).IsEqualTo("ready");
    }

    [Test]
    public async Task WorkerThatDoesNotAnswer_IsAskedAgain()
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.UploadPictureAsync(tenant);
        app.Worker.Down(picture);
        await app.UseAsync(tenant, picture, revision: 1);
        await FrappeApp.WaitUntilAsync(() => Task.FromResult(app.Worker.AskedOf(picture) > 0), "the Worker is asked");

        app.Worker.Up(picture);

        await app.ToldAsync(tenant, picture, revision: 1, "ready");
        await Assert.That(app.Worker.AskedOf(picture)).IsGreaterThan(1);
    }

    [Test]
    public async Task PictureThatCannotBePreparedInTime_IsSaid_AndTheSameFileMayDoLater()
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.UploadPictureAsync(tenant);
        app.Worker.Down(picture);
        using MetricRecorder ended = new("frappe.media.pictures", everywhere: true);
        await app.UseAsync(tenant, picture, revision: 1);

        await app.DeliverAsync(tenant, "picture.late");

        var told = await app.ToldAsync(tenant, picture, revision: 1, "refused");
        await Assert.That(told.GetProperty("reason").GetString()).IsEqualTo("failed");
        await Assert.That(ended.Measurements.Any(one => one.Labels["frappe.media.outcome"] is "failed")).IsTrue();
        app.Worker.Up(picture);
        await app.UseAsync(tenant, picture, revision: 2);
        await app.ToldAsync(tenant, picture, revision: 2, "ready");
    }

    [Test]
    public async Task AlarmOfAPictureThatIsReady_SaysNothing()
    {
        var tenant = await app.NewTenantAsync();
        var (picture, _) = await app.ReadyAsync(tenant);

        await app.DeliverAsync(tenant, "picture.late");

        await Assert.That(await app.StateAsync(tenant, picture)).IsEqualTo("ready");
        await Assert.That(await app.EventsAsync(tenant, "frappe.media.picture.refused.v1")).IsEmpty();
    }

    /// <summary>A menu with a hundred photos holds up neither the mails nor whoever opens them.</summary>
    [Test]
    public async Task ManyPicturesAtOnce_ArePreparedFourAtATime()
    {
        var tenant = await app.NewTenantAsync();
        List<Guid> pictures = [];
        var inside = 0;
        var isFifthIn = false;
        for (var index = 0; index < 8; index++)
        {
            var picture = await app.UploadPictureAsync(tenant, $"dish {index}");
            pictures.Add(picture);
            app.Worker.Meanwhile(picture, HoldAsync);
        }

        await Task.WhenAll(pictures.Select(picture => app.UseAsync(tenant, picture, revision: 1)));
        foreach (var picture in pictures)
            await app.ToldAsync(tenant, picture, revision: 1, "ready");

        await Assert.That(isFifthIn).IsFalse();

        // Each one stays a while, to see whether a fifth comes in beside it.
        async Task HoldAsync()
        {
            Interlocked.Increment(ref inside);
            try
            {
                await FrappeApp.WaitUntilAsync(
                    () => Task.FromResult(Volatile.Read(ref inside) > 4),
                    "a fifth comes in",
                    TimeSpan.FromMilliseconds(700)
                );
                isFifthIn = true;
            }
            catch (TimeoutException)
            {
                Interlocked.Decrement(ref inside);
            }
        }
    }
}
