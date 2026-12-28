using Frappe.Platform.Contracts;

namespace Frappe.Media.Contracts.Events;

/// <summary>A picture will not be seen. Whoever uses it goes back to the one it had, or to none.</summary>
/// <param name="PictureId">The picture.</param>
/// <param name="UsedAs">What it was for.</param>
/// <param name="Revision">The change of whoever uses it that asked for it.</param>
/// <param name="Reason">
/// Why: <c>missing</c>, <c>not_a_picture</c>, <c>unreadable</c>, <c>too_big</c>, or <c>failed</c> when it could not be
/// prepared in time and the same file may do later.
/// </param>
[Event("media.picture.refused")]
public sealed record PictureRefusedV1(Guid PictureId, string UsedAs, long Revision, string Reason) : IIntegrationEvent;
