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

        var isOpen = await galleries.IsOpenAsync(CancellationToken.None);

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
