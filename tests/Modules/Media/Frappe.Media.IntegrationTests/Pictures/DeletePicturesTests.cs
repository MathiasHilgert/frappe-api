using Frappe.Businesses.Contracts.Events;
using Frappe.Platform.Scheduling;

namespace Frappe.Media.IntegrationTests.Pictures;

/// <summary>What nobody uses goes, with its files, and what somebody uses stays.</summary>
[ClassDataSource<MediaApp>(Shared = SharedType.PerTestSession), NotInParallel(nameof(DeletePicturesTests))]
public sealed class DeletePicturesTests(MediaApp app)
{
    [Test]
    public async Task PictureNobodyUsed_GoesTheDayAfter()
    {
        var tenant = await app.NewTenantAsync();
        var unused = await app.UploadPictureAsync(tenant);
        var (used, told) = await app.ReadyAsync(tenant);

        await CleanAsync(tenant, hours: 23);
        var before = await app.StateAsync(tenant, unused);
        await CleanAsync(tenant, hours: 2);

        await Assert.That(before).IsEqualTo("requested");
        await Assert.That(await app.StateAsync(tenant, unused)).IsNull();
        await Assert.That(await app.FilesAsync(tenant, unused)).IsEmpty();
        await Assert.That(await app.StateAsync(tenant, used)).IsEqualTo("ready");
        await Assert.That(await PictureSteps.IsSeenAsync(told)).IsTrue();
    }

    [Test]
    public async Task PictureThatWasTakenAway_GoesAMonthLater_WithEveryFile()
    {
        var tenant = await app.NewTenantAsync();
        var (picture, told) = await app.ReadyAsync(tenant);
        await app.RetireAsync(tenant, picture, revision: 2);

        await CleanAsync(tenant, hours: 29 * 24);
        var isSeen = await PictureSteps.IsSeenAsync(told);
        await CleanAsync(tenant, hours: 25);

        await Assert.That(isSeen).IsTrue();
        await Assert.That(await PictureSteps.IsSeenAsync(told)).IsFalse();
        await Assert.That(await app.StateAsync(tenant, picture)).IsNull();
        await Assert.That(await app.FilesAsync(tenant, picture)).IsEmpty();
    }

    /// <summary>Whoever deleted it stopped half way: the next one goes on, and until then nobody uses it.</summary>
    [Test]
    public async Task PictureThatIsGoing_IsUsedByNobody_AndGoesTheNextTime()
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.UploadPictureAsync(tenant);
        await app.ExecuteAsOwnerAsync(
            $"SET app.tenant_id = '{tenant}'; UPDATE media.pictures SET state = 'going', goes_at = now() - interval '1 hour' WHERE id = '{picture}'"
        );

        await app.UseAsync(tenant, picture, revision: 1);
        var told = await app.ToldAsync(tenant, picture, revision: 1, "refused");
        await CleanAsync(tenant, hours: 0);

        await Assert.That(told.GetProperty("reason").GetString()).IsEqualTo("missing");
        await Assert.That(await app.StateAsync(tenant, picture)).IsNull();
        await Assert.That(await app.FilesAsync(tenant, picture)).IsEmpty();
    }

    [Test]
    public async Task MoreThanABatch_GoInOneRun()
    {
        var tenant = await app.NewTenantAsync();
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO media.pictures
              (id, tenant_id, state, revision, wants_inline, has_copies, goes_at, version, created_at, created_by, modified_at, modified_by)
            SELECT gen_random_uuid(), '{tenant}', 'refused', 1, false, false, now() - interval '1 hour', 1, now(), 'x', now(), 'x'
            FROM generate_series(1, 120)
            """
        );

        await CleanAsync(tenant, hours: 0);

        await Assert
            .That(await app.ScalarAsRuntimeAsync<long>(tenant, "SELECT count(*) FROM media.pictures"))
            .IsEqualTo(0);
    }

    /// <summary>However long it stays closed: what is over goes as in any other.</summary>
    [Test]
    public async Task BusinessThatDoesNotWork_IsCleanedToo()
    {
        var tenant = await app.NewTenantAsync(active: false);
        var unused = await app.UploadPictureAsync(tenant);
        var (retired, _) = await app.ReadyAsync(tenant);
        await app.RetireAsync(tenant, retired, revision: 2);

        await CleanAsync(tenant, hours: 31 * 24);

        await Assert.That(await app.StateAsync(tenant, unused)).IsNull();
        await Assert.That(await app.StateAsync(tenant, retired)).IsNull();
        await Assert.That(await app.FilesAsync(tenant, unused)).IsEmpty();
        await Assert.That(await app.FilesAsync(tenant, retired)).IsEmpty();
    }

    /// <summary>The store did not answer for so long that nobody tried any more to hide what a closed business shows.</summary>
    [Test]
    public async Task ClosedBusinessThatStillShowsAPicture_IsHiddenTheDayAfter()
    {
        var tenant = await app.NewTenantAsync();
        var (_, told) = await app.ReadyAsync(tenant);
        await app.TellAsync(
            tenant,
            "businesses.business.reopened",
            new BusinessReopenedV1(tenant.Value, TimeProvider.System.GetUtcNow()),
            version: 2
        );
        await app.ExecuteAsOwnerAsync(
            $"SET app.tenant_id = '{tenant}'; UPDATE media.galleries SET is_closed = true WHERE id = '{tenant}'"
        );

        await CleanAsync(tenant, hours: 0);

        await FrappeApp.WaitUntilAsync(
            async () => !await PictureSteps.IsSeenAsync(told),
            "the picture is hidden",
            TimeSpan.FromSeconds(30)
        );
    }

    /// <summary>
    /// Lets so many hours pass for the pictures of one business, runs the job and waits until it has visited it. The job
    /// visits every business, so it runs with the time it is: the others keep what they have.
    /// </summary>
    private async Task CleanAsync(TenantId tenant, int hours)
    {
        await app.ExecuteAsOwnerAsync(
            $"SET app.tenant_id = '{tenant}'; UPDATE media.pictures SET goes_at = goes_at - interval '{hours} hours' WHERE tenant_id = '{tenant}'"
        );
        var before = await VisitsAsync(tenant);
        var outcome = await app.Launcher.RunAsync(
            "media.delete_pictures",
            TimeProvider.System.GetUtcNow(),
            CancellationToken.None
        );
        await Assert.That(outcome).IsEqualTo(JobOutcome.Completed);
        await FrappeApp.WaitUntilAsync(
            async () => await VisitsAsync(tenant) > before,
            "the job visits the business",
            TimeSpan.FromSeconds(30)
        );
    }

    private Task<long> VisitsAsync(TenantId tenant) =>
        app.ScalarAsOwnerAsync<long>(
            $"SELECT count(*) FROM media.inbox_messages WHERE tenant_id = '{tenant}' AND consumer = 'media-DeletePicturesJob'"
        );
}
