using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Creations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Businesses.CreateBusiness;

/// <summary>
/// Tells a first request from one that is sent again because its answer was lost, which creates nothing. The row of the person
/// is held until the work ends, so their clicks take turns: the second one finds what the first one made.
/// </summary>
internal sealed class CreationTurns(ICreationRepository creations, IBusinessReader businesses, TimeProvider time)
{
    /// <summary>Waits for the turn of the person.</summary>
    /// <param name="person">Who creates.</param>
    /// <param name="id">The business this request works in.</param>
    /// <param name="key">What tells this request from the others.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    public async Task<CreationTurn> TakeAsync(
        PersonId person,
        BusinessId id,
        RequestKey key,
        CancellationToken cancellationToken
    )
    {
        var limit = await creations.HoldAsync(person, cancellationToken);
        var before = await creations.ReadAsync(person, key.Value, cancellationToken);
        return new(
            limit,
            before.PrimaryOf,
            before.Made is { } made ? await FindAgainAsync(made, id, key, cancellationToken) : null,
            time.GetUtcNow()
        );
    }

    /// <summary>From now on this request is one that was sent before.</summary>
    public void Keep(PersonId person, BusinessId id, RequestKey key, CreationTurn turn) =>
        creations.Keep(new(person, key.Value, key.RequestHash, id, turn.At));

    private async Task<Result<StoredBusiness>> FindAgainAsync(
        CreationRequest made,
        BusinessId id,
        RequestKey key,
        CancellationToken cancellationToken
    )
    {
        if (!string.Equals(made.RequestHash, key.RequestHash, StringComparison.Ordinal))
            return RequestKeyErrors.Reused;

        // The first one ended after this one was given a business of its own. Sent again, it finds the right one.
        if (made.BusinessId != id)
            return RequestKeyErrors.InProgress;

        return await businesses.FindAsync(id, made.PersonId, cancellationToken) is { } stored
            ? stored
            : BusinessErrors.NotFound;
    }
}
