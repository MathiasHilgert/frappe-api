using Frappe.Businesses.Contracts.Events;
using Frappe.Media.Application.Galleries.SettleGallery;
using Frappe.Media.Application.Pictures.PreparePicture;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Media.IntegrationTests.Galleries;

/// <summary>The host stops right after a picture was shown, and another delivery of the same message is done already.</summary>
[ClassDataSource<MediaApp>(Shared = SharedType.PerTestSession)]
public sealed class CutShortTests(MediaApp app)
{
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task PictureShownByAPreparationThatIsCutShort_IsHidden_WhenTheBusinessClosed(bool isCutShort)
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.UploadPictureAsync(tenant);
        var (firstIsIn, firstGoesOn) = (Gate(), Gate());
        app.Moments.BeforeShowing(picture, () => Pass(firstIsIn, firstGoesOn));
        await app.UseAsync(tenant, picture, revision: 1);
        await firstIsIn.Task.WaitAsync(TimeSpan.FromSeconds(30));
        var id = await app.ScalarAsOwnerAsync<Guid>(
            $"SELECT id FROM media.outbox_messages WHERE tenant_id = '{tenant}' AND subject = 'frappe.media._internal.picture.prepare'"
        );

        // The late delivery of the same message, which looked before the other one was done.
        using CancellationTokenSource stopping = new();
        var (lateIsIn, lateGoesOn) = (Gate(), Gate());
        app.Moments.BeforeShowing(picture, () => Pass(lateIsIn, lateGoesOn));
        var late = DeliverAsync<PictureToPrepare, PreparePicture>(
            tenant,
            id,
            new(new(picture), new(1)),
            stopping.Token
        );
        await lateIsIn.Task.WaitAsync(TimeSpan.FromSeconds(30));

        firstGoesOn.SetResult();
        var told = await app.ToldAsync(tenant, picture, revision: 1, "ready");
        await CloseAsync(tenant);
        await FrappeApp.WaitUntilAsync(async () => !await PictureSteps.IsSeenAsync(told), "the picture is hidden");

        await EndAsync(picture, late, lateGoesOn, stopping, isCutShort);
        var again = await DeliverAsync<PictureToPrepare, PreparePicture>(
            tenant,
            id,
            new(new(picture), new(1)),
            default
        );

        await Assert.That(again).IsEqualTo(TriggerStatus.Duplicate).Or.IsEqualTo(TriggerStatus.AlreadyHandled);
        await FrappeApp.WaitUntilAsync(
            async () => !await PictureSteps.IsSeenAsync(told),
            "the picture is hidden again"
        );
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task PicturesShownByARoundThatIsCutShort_AreHidden_WhenTheBusinessClosed(bool isCutShort)
    {
        var tenant = await app.NewTenantAsync();
        var (picture, told) = await app.ReadyAsync(tenant);
        var id = Guid.CreateVersion7();
        using CancellationTokenSource stopping = new();
        var (lateIsIn, lateGoesOn) = (Gate(), Gate());
        app.Moments.BeforeShowing(picture, () => Pass(lateIsIn, lateGoesOn));
        var late = DeliverAsync<GalleryChanged, SettleGallery>(tenant, id, new(), stopping.Token);
        await lateIsIn.Task.WaitAsync(TimeSpan.FromSeconds(30));

        // The other delivery of the same message is done, and the business closes.
        await DeliverAsync<GalleryChanged, SettleGallery>(tenant, id, new(), default);
        await CloseAsync(tenant);
        await FrappeApp.WaitUntilAsync(async () => !await PictureSteps.IsSeenAsync(told), "the picture is hidden");

        await EndAsync(picture, late, lateGoesOn, stopping, isCutShort);
        var again = await DeliverAsync<GalleryChanged, SettleGallery>(tenant, id, new(), default);

        await Assert.That(again).IsEqualTo(TriggerStatus.Duplicate).Or.IsEqualTo(TriggerStatus.AlreadyHandled);
        await FrappeApp.WaitUntilAsync(
            async () => !await PictureSteps.IsSeenAsync(told),
            "the picture is hidden again"
        );
    }

    /// <summary>A message that came once, and a store that fails once it has copied: it is tried again.</summary>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task PictureThatIsPreparedOnce_IsReadyOnce_WhenTheStoreFailsHalfway(bool closesMeanwhile)
    {
        var tenant = await app.NewTenantAsync();
        var picture = await app.UploadPictureAsync(tenant);
        app.Moments.AfterShowing(picture, async () =>
        {
            if (closesMeanwhile)
                await CloseAsync(tenant);

            throw new IOException("The store went away.");
        });

        await app.UseAsync(tenant, picture, revision: 1);

        var told = await app.ToldAsync(tenant, picture, revision: 1, "ready");
        await FrappeApp.WaitUntilAsync(
            async () => await PictureSteps.IsSeenAsync(told) != closesMeanwhile,
            "what is seen is as the business is"
        );
        await Assert.That(await app.EventsAsync(tenant, "frappe.media.picture.ready.v1")).Count().IsEqualTo(1);
    }

    private static TaskCompletionSource Gate() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static Task Pass(TaskCompletionSource isIn, TaskCompletionSource goesOn)
    {
        isIn.SetResult();
        return goesOn.Task;
    }

    private async Task EndAsync(
        Guid picture,
        Task<TriggerStatus> late,
        TaskCompletionSource goesOn,
        CancellationTokenSource stopping,
        bool isCutShort
    )
    {
        if (isCutShort)
            app.Moments.AfterShowing(picture, stopping.CancelAsync);

        goesOn.SetResult();
        if (isCutShort)
            await Assert.That(async () => await late).Throws<OperationCanceledException>();
        else
            await late;
    }

    private async Task<TriggerStatus> DeliverAsync<TMessage, TCommand>(
        TenantId tenant,
        Guid id,
        TCommand command,
        CancellationToken cancellationToken
    )
        where TCommand : ICommand<Result>
    {
        var subscriber = app
            .Services.GetRequiredService<MessageCatalog>()
            .Subscribers.Single(one => one.Message.ClrType == typeof(TMessage));
        TriggerInvocation invocation = new()
        {
            Descriptor = subscriber.Trigger,
            Principal = new TestPrincipal(
                PrincipalKind.System,
                "system",
                tenant,
                new HashSet<string>(StringComparer.Ordinal)
            ),
            MessageId = id.ToString("D"),
        };
        var outcome = await app
            .Services.GetRequiredService<ITriggerPipeline>()
            .RunAsync(
                invocation,
                (scope, token) =>
                    scope.Services.GetRequiredService<ICommandHandler<TCommand, Result>>().Handle(command, token),
                result => TriggerVerdict.Of(result),
                cancellationToken
            );
        return outcome.Status;
    }

    private Task CloseAsync(TenantId tenant)
    {
        var now = TimeProvider.System.GetUtcNow();
        return app.TellAsync(
            tenant,
            "businesses.business.closed",
            new BusinessClosedV1(tenant.Value, now, now.AddDays(30)),
            version: 2
        );
    }
}
