using Frappe.Media.Application.Galleries.SettleGallery;
using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Pictures.PreparePicture;

/// <summary>
/// Look, prepare, show and tell: no transaction is open while the picture is made smaller. It is told once it can be seen, so
/// nobody opens an address with nothing. Everything it does is the same done again, so a crash half way costs a repetition.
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
            ? await PrepareAsync(command.PictureId, looked.Value, cancellationToken)
            : null;
        if (looked.Value.IsWaiting && prepared is null)
            return PictureErrors.NotPrepared;

        return await unitOfWork.RunAsync(
            token => TellAsync(command, prepared, looked.Value.IsSeen, token),
            writesInbox: true,
            cancellationToken
        );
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
            await galleries.IsOpenAsync(cancellationToken)
        );
    }

    private async Task<Preparation?> PrepareAsync(
        PictureId picture,
        PictureToMake work,
        CancellationToken cancellationToken
    )
    {
        var started = time.GetTimestamp();
        var prepared = await preparer.PrepareAsync(picture, work.WantsInline, cancellationToken);
        MediaTelemetry.Asked(prepared, time.GetElapsedTime(started));
        if (prepared is not { Refused: null } || !work.IsSeen)
            return prepared;

        return await store.ShowAsync(picture, cancellationToken) ? prepared : null;
    }

    private async ValueTask<Result> TellAsync(
        PreparePicture command,
        Preparation? prepared,
        bool wasSeen,
        CancellationToken cancellationToken
    )
    {
        // The business was closed or opened while it was prepared, and whoever did it did not know of this one. A run that
        // was cut short may have shown it too: while the business is closed it is always looked at once more.
        var isOpen = await galleries.IsOpenAsync(cancellationToken);
        if (!isOpen || !wasSeen)
            sender.Send(new GalleryChanged());

        var picture = await pictures.HoldAsync(command.PictureId, cancellationToken);
        if (prepared is null || picture?.IsPreparingFor(command.Revision) is not true)
            return Result.Success;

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
