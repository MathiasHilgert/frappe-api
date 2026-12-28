using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Media.Application.Pictures.PreparePicture;

/// <summary>Module-private: a picture has to be prepared, unless it is used for another thing since.</summary>
[InternalMessage("picture.prepare")]
internal sealed record PictureToPrepare(Guid PictureId, long Revision) : IInternalMessage;
