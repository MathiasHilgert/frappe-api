namespace Frappe.Media.Application.Pictures.PreparePicture;

/// <summary>What has to be done with a picture.</summary>
/// <param name="IsWaiting">Whether it still waits for it.</param>
/// <param name="WantsInline">Whether a small PNG is asked for too.</param>
/// <param name="IsSeen">Whether the business is open, so everybody sees it.</param>
internal sealed record PictureToMake(bool IsWaiting, bool WantsInline, bool IsSeen);
