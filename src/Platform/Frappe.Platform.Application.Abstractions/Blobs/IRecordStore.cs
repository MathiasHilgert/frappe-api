namespace Frappe.Platform.Application.Abstractions.Blobs;

/// <summary>
/// Texts of the platform itself, of no tenant, kept outside the database: each is written once and never replaced. They go
/// through the platform, unlike the files of a tenant, so they are short.
/// </summary>
public interface IRecordStore
{
    /// <summary>Keeps a text. Keeping the same one again does no harm, so whoever was interrupted repeats it.</summary>
    /// <param name="bucket">Where: one of its own may forbid that anything there is deleted.</param>
    /// <param name="name">What it is called.</param>
    /// <param name="text">The text.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    /// <returns>Whether it is there now; not when there is another one with that name.</returns>
    ValueTask<bool> KeepAsync(string bucket, BlobName name, string text, CancellationToken cancellationToken);

    /// <summary>Reads one; <see langword="null"/> when there is none.</summary>
    ValueTask<string?> ReadAsync(string bucket, BlobName name, CancellationToken cancellationToken);
}
