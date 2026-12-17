namespace Frappe.Widgets.Application.Photos.RequestPhotoUpload;

/// <summary>Where to PUT the photo, with these headers, before it expires. Then it is attached by its id.</summary>
internal sealed record PhotoUploadResponse(
    Guid PhotoId,
    Uri Url,
    IReadOnlyDictionary<string, string> Headers,
    DateTimeOffset ExpiresAt
);
