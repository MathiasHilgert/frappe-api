namespace Frappe.Platform.Application.Abstractions.Blobs;

/// <summary>Permission to upload one blob, once, straight to the store: a PUT to the address with exactly these headers.</summary>
/// <param name="Url">The signed address. Whoever has it can use it, so it is never logged.</param>
/// <param name="Headers">The headers the signature covers; the store refuses the upload without them. A browser sets Content-Length itself.</param>
/// <param name="ExpiresAt">When the address stops working.</param>
public sealed record PresignedUpload(Uri Url, IReadOnlyDictionary<string, string> Headers, DateTimeOffset ExpiresAt);
