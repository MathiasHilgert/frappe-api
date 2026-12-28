namespace Frappe.Businesses.Domain.Profiles;

/// <summary>A logo that anybody can see.</summary>
/// <param name="Picture">Which one it is.</param>
/// <param name="LargeUrl">Where the large one is.</param>
/// <param name="SmallUrl">Where the small one is.</param>
/// <param name="Png">The small one again, to put inside a mail.</param>
internal sealed record ReadyLogo(PictureId Picture, Uri LargeUrl, Uri SmallUrl, byte[]? Png);
