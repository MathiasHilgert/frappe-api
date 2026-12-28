using Frappe.Platform.Domain;

namespace Frappe.Media.Domain.Pictures.Events;

/// <summary>A picture is seen.</summary>
/// <param name="PictureId">The picture.</param>
/// <param name="UsedAs">What it is used for.</param>
/// <param name="Revision">The change of whoever uses it.</param>
/// <param name="Inline">The small PNG in base 64, when it was asked for.</param>
internal sealed record PictureReady(PictureId PictureId, PictureUse UsedAs, Revision Revision, string? Inline)
    : IDomainEvent;
