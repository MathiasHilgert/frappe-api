using Frappe.Media.Application.Galleries.SettleGallery;
using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Galleries;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Pictures.PreparePicture;

/// <summary>
/// Look, prepare, show and tell: no transaction is open while the picture is made smaller. It is told once it can be seen, so
/// nobody opens an address with nothing: when the business was closed or opened since, it is shown once more. Everything it does is the same done again, so a crash half way costs a repetition.
/// </summary>
[ExternalEffect]
internal sealed class PreparePictureHandler(
    IUnitOfWorkScope unitOfWork,
    IPictureRepository pictures,
    IGalleryRepository galleries,
    IPicturePreparer preparer,
    IPictureStore store,
    IMessageSender sender,
    IAfterCommit afterCommit,
    TimeProvider time
) : ICommandHandler<PreparePicture, Result>
{
    public async ValueTask<Result> Handle(PreparePicture command, CancellationToken cancellationToken)
    {
        var looked = await unitOfWork.RunAsync(
            token => LookAsync(command, token),
            writesInbox: false,
            cancellationToken
        );
        if (looked.IsFailure)
            return looked.Error;

        var prepared = looked.Value.IsWaiting
            ? await PrepareAsync(command.PictureId, looked.Value.WantsInline, cancellationToken)
            : null;
        if (looked.Value.IsWaiting && prepared is null)
            return PictureErrors.NotPrepared;

        // Each time around needs that all the pictures were shown or taken down again, and it is told as it was the last time.
        var gallery = looked.Value.Gallery;
        while (true)
        {
            if (
                prepared is { Refused: null }
                && gallery.IsOpen
                && !await store.ShowAsync(command.PictureId, cancellationToken)
            )
                return PictureErrors.NotPrepared;

            var shown = gallery;
            var told = await unitOfWork.RunAsync(
                async token => await TellAsync(command, prepared, shown, token),
                writesInbox: true,
                cancellationToken
            );
            if (
                told.IsSuccess
                || !string.Equals(told.Error.Code, PictureErrors.GalleryChangedCode, StringComparison.Ordinal)
            )
                return told;

            var again = await unitOfWork.RunAsync(
                async token => Result.Of(await galleries.LookAsync(token)),
                writesInbox: false,
                cancellationToken
            );
            if (again.IsFailure)
                return again.Error;

            gallery = again.Value;
        }
    }

    private async ValueTask<Result<PictureToMake>> LookAsync(
        PreparePicture command,
        CancellationToken cancellationToken
    )
    {
        var picture = await pictures.HoldAsync(command.PictureId, cancellationToken);
        return new PictureToMake(
            picture?.IsPreparingFor(command.Revision) is true,
            picture?.WantsInline is true,
            await galleries.LookAsync(cancellationToken)
        );
    }

    private async Task<Preparation?> PrepareAsync(
        PictureId picture,
        bool wantsInline,
        CancellationToken cancellationToken
    )
    {
        var started = time.GetTimestamp();
        var prepared = await preparer.PrepareAsync(picture, wantsInline, cancellationToken);
        MediaTelemetry.Asked(prepared, time.GetElapsedTime(started));
        return prepared;
    }

    private async ValueTask<Result> TellAsync(
        PreparePicture command,
        Preparation? prepared,
        GalleryState shown,
        CancellationToken cancellationToken
    )
    {
        // The gallery is held until it is told: whoever closes or opens the business after this one finds the picture ready.
        var picture = await pictures.HoldAsync(command.PictureId, cancellationToken);
        var gallery = await galleries.HoldAsync(cancellationToken);

        // This one, or a run that was cut short, may have shown it, and whoever hid the rest did not know of it: while the
        // business is closed it is always looked at once more.
        if (!gallery.IsOpen)
            sender.Send(new GalleryChanged());

        if (prepared is null || picture?.IsPreparingFor(command.Revision) is not true)
            return Result.Success;

        if (prepared.Refused is null && gallery.IsOpen && gallery.State != shown)
            return PictureErrors.GalleryChanged;

        var now = time.GetUtcNow();
        var waited = now - (picture.AskedAt ?? now);
        if (prepared.Refused is { } reason)
        {
            picture.Refuse(reason, now);
            afterCommit.Run(() => MediaTelemetry.Refused(picture.UsedAs!, reason));
        }
        else
        {
            picture.BeReady(prepared.Inline);
            afterCommit.Run(() => MediaTelemetry.Ready(picture.UsedAs!, waited));
        }

        return Result.Success;
    }
}
