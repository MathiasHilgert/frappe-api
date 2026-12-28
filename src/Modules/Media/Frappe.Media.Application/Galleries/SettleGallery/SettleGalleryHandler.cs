using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Galleries.SettleGallery;

/// <summary>
/// It reads how the business is, copies or takes down, and reads again: when it changed meanwhile, it is done once more. So
/// two at once, or one that was interrupted, always end in what the business is.
/// </summary>
[ExternalEffect]
internal sealed class SettleGalleryHandler(
    IUnitOfWorkScope unitOfWork,
    IGalleryRepository galleries,
    IPictureRepository pictures,
    IPictureStore store,
    IMessageSender sender
) : ICommandHandler<SettleGallery, Result>
{
    private const int Page = 100;

    public async ValueTask<Result> Handle(SettleGallery command, CancellationToken cancellationToken)
    {
        var looked = await unitOfWork.RunAsync(
            async token => Result.Of(await galleries.IsOpenAsync(token)),
            writesInbox: false,
            cancellationToken
        );
        if (looked.IsFailure)
            return looked.Error;

        var settled = looked.Value ? await ShowAllAsync(cancellationToken) : Result.Success;
        if (settled.IsFailure)
            return settled;

        if (!looked.Value)
            await store.HideAllAsync(cancellationToken);

        return await unitOfWork.RunAsync(
            token => LookAgainAsync(looked.Value, token),
            writesInbox: true,
            cancellationToken
        );
    }

    private async ValueTask<Result> ShowAllAsync(CancellationToken cancellationToken)
    {
        PictureId? last = null;
        while (true)
        {
            var after = last;
            var page = await unitOfWork.RunAsync(
                async token => Result.Of(await pictures.ListSeenAsync(after, Page, token)),
                writesInbox: false,
                cancellationToken
            );
            if (page.IsFailure)
                return page.Error;

            // One that has nothing to copy was deleted since.
            foreach (var picture in page.Value)
                await store.ShowAsync(picture, cancellationToken);

            if (page.Value.Count < Page)
                return Result.Success;

            last = page.Value[^1];
        }
    }

    private async ValueTask<Result> LookAgainAsync(bool wasOpen, CancellationToken cancellationToken)
    {
        if (await galleries.IsOpenAsync(cancellationToken) != wasOpen)
            sender.Send(new GalleryChanged());

        return Result.Success;
    }
}
