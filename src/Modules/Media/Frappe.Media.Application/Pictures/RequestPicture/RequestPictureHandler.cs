using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Pictures.RequestPicture;

internal sealed class RequestPictureHandler(
    IPictureRepository pictures,
    IPictureStore store,
    IPictureAllowance allowance,
    IOncePerRun once,
    TimeProvider time
) : ICommandHandler<RequestPicture, Result<RequestedPicture>>
{
    /// <summary>
    /// Nobody chooses among so many. Several at once may pass it by a few: it is there so nobody fills the store.
    /// </summary>
    internal const int MostUnused = 50;

    public async ValueTask<Result<RequestedPicture>> Handle(RequestPicture command, CancellationToken cancellationToken)
    {
        if (await pictures.CountUnusedAsync(cancellationToken) >= MostUnused)
            return PictureErrors.TooManyWaiting;

        var wait = await once.RunAsync(
            nameof(IPictureAllowance),
            async token => await allowance.TakeAsync(token),
            cancellationToken
        );
        if (wait is { } left)
            return PictureErrors.TooManyToday(left);

        var picture = Picture.Request(time.GetUtcNow());
        pictures.Add(picture);
        var upload = await store.SignUploadAsync(picture.Id, command.Format, cancellationToken);
        return new RequestedPicture(picture.Id.Value, upload.Url, upload.Headers, upload.ExpiresAt);
    }
}
