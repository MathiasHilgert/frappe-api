namespace Frappe.Widgets.Application.Photos.GetPhoto;

/// <summary>The photo of a widget.</summary>
/// <param name="LargeUrl">Where the large one is; none while the first one is being prepared.</param>
/// <param name="SmallUrl">Where the small one is; none while the first one is being prepared.</param>
/// <param name="IsPreparing">Whether another one was chosen and will take its place in seconds.</param>
internal sealed record PhotoResponse(Uri? LargeUrl, Uri? SmallUrl, bool IsPreparing);
