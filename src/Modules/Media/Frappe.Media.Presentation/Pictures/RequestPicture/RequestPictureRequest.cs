using Frappe.Media.Application;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Media.Application.Pictures.RequestPicture.RequestPicture;

namespace Frappe.Media.Presentation.Pictures.RequestPicture;

/// <summary>The file that is about to be uploaded.</summary>
/// <param name="ContentType">Its media type: <c>image/jpeg</c>, <c>image/png</c> or <c>image/webp</c>.</param>
/// <param name="Length">Its exact size in bytes.</param>
internal sealed record RequestPictureRequest(string ContentType, long Length)
{
    public Result<Command> ToCommand(MediaSettings settings)
    {
        var v = new RequestValidator();
        var created = PictureFormat.Create(ContentType, Length, settings.MostBytes);
        var isLength = created.IsFailure && created.Error.Code is PictureFormat.LengthOutOfRangeCode;
        var format = v.Field(isLength ? "length" : "contentType", created);
        return v.Build(() => new Command(format));
    }
}
