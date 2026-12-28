using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Media.Application.Ports;

/// <summary>Whoever opens the pictures and makes them smaller. The platform opens none.</summary>
internal interface IPicturePreparer
{
    /// <summary>
    /// Reads what was uploaded and leaves its smaller copies in private. Asked again it does the same, in the same place.
    /// </summary>
    /// <returns>What came of it; none when nobody knows, and it has to be asked again later.</returns>
    [SideEffect]
    Task<Preparation?> PrepareAsync(PictureId picture, bool wantsInline, CancellationToken cancellationToken);
}
