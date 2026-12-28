using Frappe.Platform.Contracts;

namespace Frappe.Media.Contracts.Commands;

/// <summary>A module uses a picture no more. It is still seen for thirty days, where its address was kept, and then it goes.</summary>
/// <param name="PictureId">The picture.</param>
/// <param name="UsedAs">What it was used for.</param>
/// <param name="Revision">The change of whoever used it, higher than the one that used it.</param>
[Command("media.picture.retire")]
public sealed record RetirePictureV1(Guid PictureId, string UsedAs, long Revision) : IIntegrationCommand;
