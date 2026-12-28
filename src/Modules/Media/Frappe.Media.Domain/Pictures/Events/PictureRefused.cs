using Frappe.Platform.Domain;

namespace Frappe.Media.Domain.Pictures.Events;

/// <summary>A picture cannot be used.</summary>
/// <param name="PictureId">The picture.</param>
/// <param name="UsedAs">What it was for.</param>
/// <param name="Revision">The change of whoever uses it.</param>
/// <param name="Reason">Why.</param>
internal sealed record PictureRefused(PictureId PictureId, PictureUse UsedAs, Revision Revision, RefusalReason Reason)
    : IDomainEvent;
