using Frappe.Media.Application.Pictures.PreparePicture;
using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Pictures.UsePicture;

internal sealed class UsePictureHandler(
    IPictureRepository pictures,
    IGalleryRepository galleries,
    IMessageSender sender,
    IPictureAlarm alarm,
    IAfterCommit afterCommit,
    TimeProvider time
) : ICommandHandler<UsePicture, Result>
{
    public async ValueTask<Result> Handle(UsePicture command, CancellationToken cancellationToken)
    {
        var picture = await pictures.HoldAsync(command.PictureId, cancellationToken);
        if (picture?.IsFor(command.Use) is not true)
        {
            var gallery = await galleries.HoldAsync(cancellationToken);
            gallery.Miss(command.PictureId, command.Use, command.Revision);
            afterCommit.Run(() => MediaTelemetry.Refused(command.Use, RefusalReason.Missing));
            return Result.Success;
        }

        var now = time.GetUtcNow();
        if (!picture.Use(command.Use, command.Revision, command.WantsInline, now))
            return Result.Success;

        sender.Send(new PictureToPrepare(command.PictureId.Value, command.Revision.Value));
        alarm.GiveUp(command.PictureId, command.Revision, now + Picture.Patience);
        return Result.Success;
    }
}
