using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Pictures;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Media.Infrastructure.Persistence.Pictures;

internal sealed class PictureRepository(MediaDbContext context) : IPictureRepository
{
    public void Add(Picture picture) => context.Pictures.Add(picture);

    public Task<Picture?> HoldAsync(PictureId id, CancellationToken cancellationToken) =>
        context
            .Pictures.FromSql($"SELECT * FROM media.pictures WHERE id = {id.Value} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

    public Task<int> CountUnusedAsync(CancellationToken cancellationToken) =>
        context.Pictures.CountAsync(picture => picture.State == PictureState.Requested, cancellationToken);

    // An id has no order of its own in C#, and it has one in the database.
    public async Task<IReadOnlyList<PictureId>> ListSeenAsync(
        PictureId? after,
        int most,
        CancellationToken cancellationToken
    )
    {
        var last = after?.Value ?? Guid.Empty;
        return await context
            .Pictures.FromSql($"SELECT * FROM media.pictures WHERE id > {last}")
            .Where(picture => picture.HasCopies && picture.State != PictureState.Going)
            .OrderBy(picture => picture.Id)
            .Select(picture => picture.Id)
            .Take(most)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Picture>> HoldOverAsync(
        DateTimeOffset asOf,
        IReadOnlyList<PictureId> except,
        int most,
        CancellationToken cancellationToken
    )
    {
        var gone = except.Select(picture => picture.Value).ToArray();
        return await context
            .Pictures.FromSql(
                $"""
                SELECT * FROM media.pictures
                WHERE goes_at <= {asOf} AND id <> ALL ({gone})
                ORDER BY goes_at, id
                LIMIT {most}
                FOR UPDATE
                """
            )
            .ToListAsync(cancellationToken);
    }

    public async Task RemoveGoingAsync(IReadOnlyList<PictureId> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
            return;

        var going = await context
            .Pictures.Where(picture => ids.Contains(picture.Id) && picture.State == PictureState.Going)
            .ToListAsync(cancellationToken);
        context.Pictures.RemoveRange(going);
    }
}
