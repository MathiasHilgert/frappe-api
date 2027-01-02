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
            if (prepared is { Refused: null } && gallery.IsOpen)
            {
                var copied = await ShowAsync(command.PictureId, cancellationToken);
                if (copied.IsFailure)
                    return copied;
            }

            // On its own, and not with the word that this message is done: when it came twice and the other one was done first,
            // that word is refused and what goes with it is lost, and this one was the last to show the picture. A host that is
            // stopping waits for it, for the same reason.
            var asked = await unitOfWork.RunAsync(AskToLookAgainAsync, writesInbox: false, CancellationToken.None);
            if (asked.IsFailure)
                return asked;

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

    /// <summary>
    /// A store that fails may have copied something, and the message is not tried again when it came twice and the other one
    /// is done: it is looked at once more here too.
    /// </summary>
    private async ValueTask<Result> ShowAsync(PictureId picture, CancellationToken cancellationToken)
    {
        try
        {
            if (await store.ShowAsync(picture, cancellationToken))
                return Result.Success;
        }
        catch
        {
            var asked = await unitOfWork.RunAsync(AskToLookAgainAsync, writesInbox: false, CancellationToken.None);
            if (asked.IsFailure)
                return asked;

            throw;
        }

        var last = await unitOfWork.RunAsync(AskToLookAgainAsync, writesInbox: false, CancellationToken.None);
        return last.IsFailure ? last : PictureErrors.NotPrepared;
    }

    /// <summary>
    /// This run, or one that was cut short, may have shown the picture, and whoever hid the rest did not know of it: while the
    /// business is closed it is always looked at once more. One that closes after this finds the picture where it hides it.
    /// </summary>
    private async ValueTask<Result> AskToLookAgainAsync(CancellationToken cancellationToken)
    {
        if (!(await galleries.LookAsync(cancellationToken)).IsOpen)
            sender.Send(new GalleryChanged());

        return Result.Success;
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
