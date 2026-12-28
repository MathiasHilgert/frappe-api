using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Creations;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Ports;

/// <summary>What somebody created, which is what tells a first request from one that is sent again.</summary>
internal interface ICreationRepository
{
    /// <summary>
    /// The business a request works in: the one it created the first time, while that person still owns it, or the id of
    /// one that is being born.
    /// </summary>
    ValueTask<Result<Guid>> FindOrNewAsync(PersonId person, string key, CancellationToken cancellationToken);

    /// <summary>
    /// Holds the row of the person until the work ends, so what they create at the same time takes turns, and says how
    /// many businesses they may be the primary owner of.
    /// </summary>
    Task<int> HoldAsync(PersonId person, CancellationToken cancellationToken);

    /// <summary>What there is of that person once their row is held.</summary>
    Task<CreationsSoFar> ReadAsync(PersonId person, string key, CancellationToken cancellationToken);

    void Keep(CreationRequest request);

    /// <summary>Holds the row of the person as <see cref="HoldAsync"/> does, and gives it to be changed.</summary>
    Task<CreationLimit> HoldLimitAsync(PersonId person, CancellationToken cancellationToken);
}
