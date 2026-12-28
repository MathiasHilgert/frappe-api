using Frappe.Platform.Contracts;

namespace Frappe.Media.Contracts.Events;

/// <summary>
/// A picture can be seen by anybody, at addresses that never change: another picture has others. While its business is closed
/// or suspended nobody sees it, and they work again when it opens. Every module that uses pictures gets those of all: drop
/// what is used as something that is not yours.
/// </summary>
/// <param name="PictureId">The picture.</param>
/// <param name="UsedAs">What it is used for.</param>
/// <param name="Revision">The change of whoever uses it that asked for it.</param>
/// <param name="LargeUrl">In WebP, 512 points on its longest side at most.</param>
/// <param name="SmallUrl">In WebP, 128 points on its longest side at most.</param>
/// <param name="InlinePng">In PNG and base 64, 128 points on its longest side at most; none when it was not asked for.</param>
[Event("media.picture.ready")]
public sealed record PictureReadyV1(
    Guid PictureId,
    string UsedAs,
    long Revision,
    Uri LargeUrl,
    Uri SmallUrl,
    string? InlinePng
) : IIntegrationEvent;
