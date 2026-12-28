using Frappe.Media.Application.Ports;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Pictures.RetirePicture;

internal sealed class RetirePictureHandler(IPictureRepository pictures, TimeProvider time)
    : ICommandHandler<RetirePicture, Result>
{
    public async ValueTask<Result> Handle(RetirePicture command, CancellationToken cancellationToken)
    {
        var picture = await pictures.HoldAsync(command.PictureId, cancellationToken);
        if (picture?.IsFor(command.Use) is true)
            picture.Retire(command.Use, command.Revision, time.GetUtcNow());

        return Result.Success;
    }
}
