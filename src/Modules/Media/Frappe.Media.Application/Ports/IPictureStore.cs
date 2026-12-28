using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Media.Application.Ports;

/// <summary>
/// The files of the pictures of the current business. What is uploaded and what is made of it stay in private, and a copy of
/// what is made is put where everybody sees it. The bytes never pass through the platform.
/// </summary>
internal interface IPictureStore
{
    /// <summary>
    /// Signs an upload of exactly this type and size. It creates the file and can never replace one, so what was looked at
    /// is what stays.
    /// </summary>
    ValueTask<PictureUpload> SignUploadAsync(
        PictureId picture,
        PictureFormat format,
        CancellationToken cancellationToken
    );

    /// <summary>Copies what was made of a picture to where everybody sees it. Done again, it changes nothing.</summary>
    /// <returns>Whether there was something to copy.</returns>
    [SideEffect]
    Task<bool> ShowAsync(PictureId picture, CancellationToken cancellationToken);

    /// <summary>Takes down every picture of the business. What is private stays.</summary>
    [SideEffect]
    Task HideAllAsync(CancellationToken cancellationToken);

    /// <summary>Deletes everything of a picture, wherever it is.</summary>
    [SideEffect]
    Task DeleteAsync(PictureId picture, CancellationToken cancellationToken);

    /// <summary>Deletes everything of a business that was erased. Whoever asks works for none.</summary>
    /// <returns>Whether nothing is left.</returns>
    [SideEffect]
    Task<bool> DeleteAllOfAsync(TenantId tenant, CancellationToken cancellationToken);
}
