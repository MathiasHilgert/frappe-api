using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Pictures.GiveUpPicture;

internal sealed class GiveUpPictureHandler(IPictureRepository pictures, IAfterCommit afterCommit, TimeProvider time)
    : ICommandHandler<GiveUpPicture, Result>
{
    public async ValueTask<Result> Handle(GiveUpPicture command, CancellationToken cancellationToken)
    {
        var picture = await pictures.HoldAsync(command.PictureId, cancellationToken);
        if (picture?.IsPreparingFor(command.Revision) is not true)
            return Result.Success;

        picture.Refuse(RefusalReason.Failed, time.GetUtcNow());
        afterCommit.Run(() => MediaTelemetry.Refused(picture.UsedAs!, RefusalReason.Failed));
        return Result.Success;
    }
}
