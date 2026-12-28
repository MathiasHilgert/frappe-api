using Frappe.Media.Domain.Galleries;

namespace Frappe.Media.Application.Pictures.PreparePicture;

/// <summary>What has to be done with a picture.</summary>
/// <param name="IsWaiting">Whether it still waits for it.</param>
/// <param name="WantsInline">Whether a small PNG is asked for too.</param>
/// <param name="Gallery">How the gallery was: while it is open everybody sees it.</param>
internal sealed record PictureToMake(bool IsWaiting, bool WantsInline, GalleryState Gallery);
