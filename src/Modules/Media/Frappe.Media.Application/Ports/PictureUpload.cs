namespace Frappe.Media.Application.Ports;

/// <summary>Where to PUT the file, with these headers and no others, before it expires.</summary>
internal sealed record PictureUpload(Uri Url, IReadOnlyDictionary<string, string> Headers, DateTimeOffset ExpiresAt);
