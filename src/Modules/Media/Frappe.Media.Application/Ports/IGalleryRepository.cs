using Frappe.Media.Domain.Galleries;

namespace Frappe.Media.Application.Ports;

internal interface IGalleryRepository
{
    /// <summary>
    /// The gallery of the current business, which is made the first time, and nobody else changes it until the unit of work
    /// ends.
    /// </summary>
    Task<Gallery> HoldAsync(CancellationToken cancellationToken);

    /// <summary>Whether the pictures of the current business are seen.</summary>
    Task<bool> IsOpenAsync(CancellationToken cancellationToken);
}
