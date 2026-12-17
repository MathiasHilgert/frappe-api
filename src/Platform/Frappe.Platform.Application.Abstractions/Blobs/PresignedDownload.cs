namespace Frappe.Platform.Application.Abstractions.Blobs;

/// <summary>Permission to download one blob straight from the store: a GET to the address.</summary>
/// <param name="Url">The signed address. Whoever has it can use it, so it is never logged.</param>
/// <param name="ExpiresAt">When the address stops working.</param>
public sealed record PresignedDownload(Uri Url, DateTimeOffset ExpiresAt);
