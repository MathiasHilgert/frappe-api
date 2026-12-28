using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Media.Application.Pictures.GiveUpPicture;

/// <summary>Module-private: a picture had until now to be prepared.</summary>
[InternalMessage("picture.late")]
internal sealed record PictureIsLate(Guid PictureId, long Revision) : IInternalMessage;
