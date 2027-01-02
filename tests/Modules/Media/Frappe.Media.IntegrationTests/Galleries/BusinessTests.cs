using Frappe.Businesses.Contracts.Events;
using Frappe.Media.Infrastructure.Persistence;
using Frappe.Media.Infrastructure.Persistence.Galleries;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Media.IntegrationTests.Galleries;

/// <summary>What is seen of a business that is closed or suspended: nothing, until it opens again.</summary>
[ClassDataSource<MediaApp>(Shared = SharedType.PerTestSession)]
public sealed class BusinessTests(MediaApp app)
{
    [Test]
    public async Task PicturesOfAClosedBusiness_AreNotSeen_UntilItOpens()
    {
        var (tenant, other) = (await app.NewTenantAsync(), await app.NewTenantAsync());
        var (picture, told) = await app.ReadyAsync(tenant);
        var (_, ofOther) = await app.ReadyAsync(other);

        await CloseAsync(tenant, version: 2);
        await SeenAsync(told, false);
        await ReopenAsync(tenant, version: 3);
        await SeenAsync(told, true);

        await Assert.That(app.Worker.AskedOf(picture)).IsEqualTo(1);
        await Assert.That(await PictureSteps.IsSeenAsync(ofOther)).IsTrue();
    }

    [Test]
    public async Task BusinessThatOpensWhileItIsSuspended_IsNotSeenYet()
    {
        var tenant = await app.NewTenantAsync();
        var (_, told) = await app.ReadyAsync(tenant);
        await CloseAsync(tenant, version: 2);
        await SuspendAsync(tenant, version: 3);
        await SeenAsync(told, false);

        await ReopenAsync(tenant, version: 4);
        var changes = await ChangesAsync(tenant);
        await ReinstateAsync(tenant, version: 5);

        await Assert.That(changes).IsEqualTo(1);
        await SeenAsync(told, true);
    }

    [Test]
    public async Task EventThatArrivesLate_ChangesNothing()
    {
        var tenant = await app.NewTenantAsync();
        var (_, told) = await app.ReadyAsync(tenant);

        await ReopenAsync(tenant, version: 3);
        await CloseAsync(tenant, version: 2);

        await Assert
            .That(await app.ScalarAsRuntimeAsync<bool>(tenant, "SELECT is_closed FROM media.galleries"))
            .IsFalse();
        await Assert.That(await PictureSteps.IsSeenAsync(told)).IsTrue();
    }

    [Test]
    public async Task PicturePreparedInAClosedBusiness_IsReady_AndIsSeenWhenItOpens()
    {
        var tenant = await app.NewTenantAsync();
        await CloseAsync(tenant, version: 2);
        var (_, told) = await app.ReadyAsync(tenant);
        var isSeen = await PictureSteps.IsSeenAsync(told);

        await ReopenAsync(tenant, version: 3);

        await Assert.That(isSeen).IsFalse();
        await SeenAsync(told, true);
    }

    /// <summary>It was closed between looking at it and showing the picture: whoever hid the rest did not know of this one.</summary>
    [Test]
    public async Task BusinessThatClosesWhileAPictureIsPrepared_ShowsNothing()
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.UploadPictureAsync(tenant);
        app.Worker.Meanwhile(picture, () => CloseAsync(tenant, version: 2));

        await app.UseAsync(tenant, picture, revision: 1);

        var told = await app.ToldAsync(tenant, picture, revision: 1, "ready");
        await SeenAsync(told, false);
        // Once for whoever closed it, and once more for whoever was preparing a picture.
        await Assert.That(await ChangesAsync(tenant)).IsEqualTo(2);
    }

    /// <summary>
    /// It was closed and opened again between showing the picture and saying that it is ready: what was put up was taken down,
    /// and whoever put the rest up again did not know of this one.
    /// </summary>
    [Test]
    public async Task BusinessThatClosesAndOpensWhileAPictureIsPrepared_ShowsItAsSoonAsItIsReady()
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.UploadPictureAsync(tenant);
        app.Moments.AfterShowing(picture, async () =>
        {
            await CloseAsync(tenant, version: 2);
            await SettledAsync(tenant, changes: 1);
            await ReopenAsync(tenant, version: 3);
            await SettledAsync(tenant, changes: 2);
        });

        await app.UseAsync(tenant, picture, revision: 1);

        var told = await app.ToldAsync(tenant, picture, revision: 1, "ready");
        await Assert.That(await PictureSteps.IsSeenAsync(told)).IsTrue();
    }

    /// <summary>
    /// The business is open again and its pictures are still being taken down, slowly, from when it was closed. That takes
    /// down the one that was just put, and the look that follows does not list it, because nobody was told of it yet.
    /// </summary>
    [Test]
    public async Task PictureThatIsTakenDownByWhoeverWasLate_IsSeenOnceItIsReady()
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.UploadPictureAsync(tenant);
        TaskCompletionSource isLate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource goesOn = new(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Moments.BeforeHiding(tenant, () =>
        {
            isLate.SetResult();
            return goesOn.Task;
        });
        app.Moments.AfterShowing(picture, async () =>
        {
            goesOn.SetResult();
            await SettledAsync(tenant, changes: 3);
        });
        await CloseAsync(tenant, version: 2);
        await isLate.Task.WaitAsync(TimeSpan.FromSeconds(30));
        await ReopenAsync(tenant, version: 3);

        await app.UseAsync(tenant, picture, revision: 1);

        var told = await app.ToldAsync(tenant, picture, revision: 1, "ready");
        await SeenAsync(told, expected: true);
    }

    /// <summary>
    /// The same change was delivered twice, and the second one was done while the first was still taking pictures down. That
    /// one ends last, so it is the one that has to say that the business is open again.
    /// </summary>
    [Test]
    public async Task ChangeThatIsDeliveredTwice_LeavesThePicturesAsTheBusinessIs()
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.UploadPictureAsync(tenant);
        await app.UseAsync(tenant, picture, revision: 1);
        var told = await app.ToldAsync(tenant, picture, revision: 1, "ready");
        TaskCompletionSource isLate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource goesOn = new(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Moments.BeforeHiding(tenant, () =>
        {
            isLate.SetResult();
            return goesOn.Task;
        });
        await CloseAsync(tenant, version: 2);
        await isLate.Task.WaitAsync(TimeSpan.FromSeconds(30));
        // The job that deletes pictures may have looked at this business too, and what it asked for is handled already.
        await app.ExecuteAsOwnerAsync(
            $"""
            INSERT INTO media.inbox_messages (consumer, message_id, tenant_id, processed_at)
            SELECT 'media-GalleryChangedSubscriber', id::text, tenant_id, now() FROM media.outbox_messages
            WHERE tenant_id = '{tenant}' AND subject = 'frappe.media._internal.gallery.changed'
            ON CONFLICT DO NOTHING
            """
        );
        await ReopenAsync(tenant, version: 3);
        await SettledAsync(tenant, changes: 2);

        goesOn.SetResult();

        await SettledAsync(tenant, changes: 3);
        await SeenAsync(told, expected: true);
    }

    /// <summary>
    /// The same picture was sent twice to be prepared. One was late and puts it up when the other told of it already and the
    /// business closed since: it is the last to act, so it is the one that has to say that it is looked at once more. Also when
    /// the store fails once it has copied something: nobody tries that message again, because the other one is done.
    /// </summary>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task PictureThatIsPreparedTwice_IsNotSeen_WhenTheBusinessClosedInBetween(bool doesTheStoreFail)
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.UploadPictureAsync(tenant);
        TaskCompletionSource isLate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource goesOn = new(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Moments.BeforeShowing(picture, () =>
        {
            isLate.SetResult();
            return goesOn.Task;
        });
        await app.UseAsync(tenant, picture, revision: 1);
        await isLate.Task.WaitAsync(TimeSpan.FromSeconds(30));
        await app.PrepareAgainAsync(tenant, picture, revision: 1);
        var told = await app.ToldAsync(tenant, picture, revision: 1, "ready");
        await CloseAsync(tenant, version: 2);
        await SettledAsync(tenant, changes: 1);
        await SeenAsync(told, expected: false);

        if (doesTheStoreFail)
            app.Moments.AfterShowing(picture, () => throw new IOException("The store went away."));

        goesOn.SetResult();

        // Once for whoever closed it, and once more for the one that was late.
        await FrappeApp.WaitUntilAsync(async () => await ChangesAsync(tenant) == 2, "it is asked to look once more");
        await SeenAsync(told, expected: false);
        await Assert.That(await app.EventsAsync(tenant, "frappe.media.picture.ready.v1")).Count().IsEqualTo(1);

        await ReopenAsync(tenant, version: 3);
        await SeenAsync(told, expected: true);
    }

    /// <summary>With no version nobody knows whether it is news, so it is kept for whoever looks at what failed.</summary>
    [Test]
    public async Task EventThatDoesNotSayItsVersion_IsNotLost()
    {
        var tenant = await app.NewTenantAsync();

        await app.TellAsync(
            tenant,
            "businesses.business.suspended",
            new BusinessSuspendedV1(tenant.Value, TimeProvider.System.GetUtcNow()),
            isHandled: false
        );

        await FrappeApp.WaitUntilAsync(
            async () => (await app.Broker.DeadLettersAsync("media", tenant)).Count > 0,
            "the event is a dead letter"
        );
    }

    /// <summary>It is asked twice for each picture that is prepared, whoever has how many.</summary>
    [Test]
    public async Task WhetherABusinessIsOpen_IsReadByItsKey()
    {
        var tenant = await app.NewTenantAsync();
        await using var scope = app.Services.CreateAsyncScope();
        await using var session = await scope
            .ServiceProvider.GetRequiredService<IUnitOfWorkFactory>()
            .BeginAsync(scope.ServiceProvider, new(tenant, ReadOnly: true), CancellationToken.None);
        GalleryRepository galleries = new(
            scope.ServiceProvider.GetRequiredService<MediaDbContext>(),
            new TestPrincipal(PrincipalKind.System, "test", tenant, new HashSet<string>(StringComparer.Ordinal)),
            TimeProvider.System
        );
        using var recorder = new StatementRecorder();

        var isOpen = (await galleries.LookAsync(CancellationToken.None)).IsOpen;

        var asked = recorder.Statements;
        await Assert.That(isOpen).IsTrue();
        await Assert.That(asked).IsNotEmpty();
        foreach (var statement in asked)
        {
            var reads = await app.ReadsOfAsync(tenant, statement);
            await Assert.That(reads.Where(read => read.IsWhole)).IsEmpty();
        }
    }

    private static Task SeenAsync(JsonElement told, bool expected) =>
        FrappeApp.WaitUntilAsync(
            async () => await PictureSteps.IsSeenAsync(told) == expected,
            expected ? "the picture is seen" : "the picture is hidden"
        );

    /// <summary>What is seen was put as the business is, that many times.</summary>
    private Task SettledAsync(TenantId tenant, int changes) =>
        FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsOwnerAsync<long>(
                    $"""
                    SELECT count(*) FROM media.outbox_messages AS change
                    JOIN media.inbox_messages AS handled ON handled.message_id = change.id::text
                    WHERE change.tenant_id = '{tenant}' AND change.subject = 'frappe.media._internal.gallery.changed'
                    """
                ) >= changes,
            "what is seen is as the business is"
        );

    /// <summary>
    /// How many times what is seen of a business was looked at again. The job that deletes pictures does it too for each
    /// closed business, and other tests run it whenever they like: those times are not counted.
    /// </summary>
    private Task<long> ChangesAsync(TenantId tenant) =>
        app.ScalarAsOwnerAsync<long>(
            $"""
            SELECT count(*) FROM media.outbox_messages
            WHERE tenant_id = '{tenant}' AND subject = 'frappe.media._internal.gallery.changed'
                AND causation_id NOT IN (
                    SELECT message_id FROM media.inbox_messages WHERE consumer = 'media-DeletePicturesJob'
                )
            """
        );

    private Task CloseAsync(TenantId tenant, long version)
    {
        var now = TimeProvider.System.GetUtcNow();
        BusinessClosedV1 closed = new(tenant.Value, now, now.AddDays(30));
        return app.TellAsync(tenant, "businesses.business.closed", closed, version);
    }

    private Task ReopenAsync(TenantId tenant, long version) =>
        app.TellAsync(
            tenant,
            "businesses.business.reopened",
            new BusinessReopenedV1(tenant.Value, TimeProvider.System.GetUtcNow()),
            version
        );

    private Task SuspendAsync(TenantId tenant, long version) =>
        app.TellAsync(
            tenant,
            "businesses.business.suspended",
            new BusinessSuspendedV1(tenant.Value, TimeProvider.System.GetUtcNow()),
            version
        );

    private Task ReinstateAsync(TenantId tenant, long version) =>
        app.TellAsync(
            tenant,
            "businesses.business.reinstated",
            new BusinessReinstatedV1(tenant.Value, TimeProvider.System.GetUtcNow()),
            version
        );
}
