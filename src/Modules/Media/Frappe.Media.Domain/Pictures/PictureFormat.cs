namespace Frappe.Media.Domain.Pictures;

/// <summary>What is about to be uploaded, as the client says it.</summary>
/// <param name="Type">Its media type.</param>
/// <param name="Length">Its exact size.</param>
internal sealed record PictureFormat(PictureType Type, PictureLength Length);
