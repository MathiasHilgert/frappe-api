using Frappe.Media.Application.Galleries.SettleGallery;
using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Pictures.DeletePictures;

/// <summary>
/// First it is written that they go, so no module uses one meanwhile; then their files are deleted, and at last they are
/// forgotten. Whoever is interrupted leaves them going, and the next one goes on. What a closed business still shows is hidden.
/// </summary>
[ExternalEffect]
internal sealed class DeletePicturesHandler(
    IUnitOfWorkScope unitOfWork,
    IPictureRepository pictures,
    IGalleryRepository galleries,
    IPictureStore store,
    IMessageSender sender
) : ICommandHandler<DeletePictures, Result>
{
    internal const int Batch = 50;

    /// <summary>More than a business leaves in a day by far. What is over it goes the day after.</summary>
    internal const int MostBatches = 20;

    public async ValueTask<Result> Handle(DeletePictures command, CancellationToken cancellationToken)
    {
        IReadOnlyList<PictureId> going = [];
        for (var batch = 0; batch < MostBatches; batch++)
        {
            var next = await unitOfWork.RunAsync(
                token => NextAsync(command.AsOf, going, token),
                writesInbox: false,
                cancellationToken
            );
            if (next.IsFailure)
                return next.Error;

            going = next.Value;
            if (going.Count == 0)
                break;

            foreach (var picture in going)
                await store.DeleteAsync(picture, cancellationToken);
        }

        return await unitOfWork.RunAsync(token => ForgetAsync(going, token), writesInbox: true, cancellationToken);
    }

    /// <summary>Forgets the ones whose files are gone, and takes the ones that follow.</summary>
    private async ValueTask<Result<IReadOnlyList<PictureId>>> NextAsync(
        DateTimeOffset asOf,
        IReadOnlyList<PictureId> gone,
        CancellationToken cancellationToken
    )
    {
        await pictures.RemoveGoingAsync(gone, cancellationToken);
        var next = await pictures.HoldOverAsync(asOf, gone, Batch, cancellationToken);
        foreach (var picture in next)
            picture.Go();

        return Result.Of<IReadOnlyList<PictureId>>([.. next.Select(picture => picture.Id)]);
    }

    private async ValueTask<Result> ForgetAsync(IReadOnlyList<PictureId> gone, CancellationToken cancellationToken)
    {
        await pictures.RemoveGoingAsync(gone, cancellationToken);

        // The store may have been out of reach for longer than hiding them is tried: a closed business is hidden again each day.
        if (!(await galleries.LookAsync(cancellationToken)).IsOpen)
            sender.Send(new GalleryChanged());

        return Result.Success;
    }
}
