using Frappe.Media.Domain.Pictures;

namespace Frappe.Media.Application.Ports;

internal interface IPictureRepository
{
    void Add(Picture picture);

    /// <summary>The picture, and nobody else changes it until the unit of work ends.</summary>
    Task<Picture?> HoldAsync(PictureId id, CancellationToken cancellationToken);

    /// <summary>How many were asked for and nobody has used.</summary>
    Task<int> CountUnusedAsync(CancellationToken cancellationToken);

    /// <summary>The ones that have copies to show, in order of their ids.</summary>
    /// <param name="after">The last one of the page before; none for the first.</param>
    /// <param name="most">How many at most.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    Task<IReadOnlyList<PictureId>> ListSeenAsync(PictureId? after, int most, CancellationToken cancellationToken);

    /// <summary>The ones whose files may be deleted by a moment, and nobody else changes them until the unit of work ends.</summary>
    /// <param name="asOf">The moment.</param>
    /// <param name="except">The ones that are being forgotten in this unit of work: the database still has them.</param>
    /// <param name="most">How many at most.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    Task<IReadOnlyList<Picture>> HoldOverAsync(
        DateTimeOffset asOf,
        IReadOnlyList<PictureId> except,
        int most,
        CancellationToken cancellationToken
    );

    /// <summary>Forgets the ones of those that are going.</summary>
    Task RemoveGoingAsync(IReadOnlyList<PictureId> ids, CancellationToken cancellationToken);
}
