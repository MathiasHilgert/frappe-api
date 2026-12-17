namespace Frappe.Platform.Application.Abstractions.Blobs;

/// <summary>
/// The files of the current tenant. Bytes never pass through the platform: a client uploads and downloads with an
/// address signed for one blob, and the platform only decides who gets one.
/// </summary>
public interface IBlobStore
{
    /// <summary>
    /// Signs an upload of exactly this type and size. It creates the blob and can never replace one, so what was
    /// checked after the upload is what stays.
    /// </summary>
    ValueTask<PresignedUpload> CreateUploadAsync(
        BlobName name,
        string contentType,
        long length,
        CancellationToken cancellationToken
    );

    /// <summary>Signs a download. A browser saves the file and never opens it as a page of the store.</summary>
    ValueTask<PresignedDownload> CreateDownloadAsync(BlobName name, CancellationToken cancellationToken);

    /// <summary>Asks the store about a blob; <see langword="null"/> when nobody uploaded it.</summary>
    ValueTask<BlobInfo?> FindAsync(BlobName name, CancellationToken cancellationToken);

    /// <summary>Deletes a blob for good. Deleting one that is not there succeeds.</summary>
    [SideEffect]
    ValueTask DeleteAsync(BlobName name, CancellationToken cancellationToken);
}
