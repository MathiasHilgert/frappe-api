using Frappe.Platform.Contracts;

namespace Frappe.Media.Contracts.Commands;

/// <summary>
/// A module uses a picture from now on. It is prepared in seconds, and answered with a <c>PictureReadyV1</c> or a
/// <c>PictureRefusedV1</c>, twenty minutes later at the latest. Until then the module says that it is being prepared.
/// </summary>
/// <param name="PictureId">The picture, as whoever uploaded it knows it. One that is not of the business is answered as missing.</param>
/// <param name="UsedAs">
/// What it is used for, starting with the module: <c>businesses.logo</c>. Where a business has many of them, which one too:
/// <c>widgets.photo:7</c>. It comes back in the answer, and a picture is of the first one that used it: for another it is
/// missing.
/// </param>
/// <param name="Revision">
/// A number that grows with each change of whoever uses it, such as the version of its aggregate. One that is not higher
/// than the last of the picture is ignored, because messages arrive in any order.
/// </param>
/// <param name="WithInline">Whether the answer brings a small PNG too, to put inside a mail.</param>
[Command("media.picture.use")]
public sealed record UsePictureV1(Guid PictureId, string UsedAs, long Revision, bool WithInline) : IIntegrationCommand;
