namespace Frappe.Platform.Application.Abstractions.Blobs;

/// <summary>What the store says about a blob it has.</summary>
/// <param name="Length">Its size in bytes.</param>
/// <param name="ContentType">The type it was uploaded with, which the store does not verify.</param>
public sealed record BlobInfo(long Length, string ContentType);
