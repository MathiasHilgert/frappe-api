using Frappe.Platform.Primitives;

namespace Frappe.Identity.Contracts;

/// <summary>
/// What other modules may read of people, synchronously. It answers about whoever the caller already knows, and never
/// searches. What it says is of a person: use it and forget it. Do not store, log, cache or publish it.
/// </summary>
public interface IIdentityFacade
{
    /// <summary>The most people one call answers about.</summary>
    const int MaxPeople = 10;

    /// <summary>
    /// Who these people are, in no order. Whoever has no account is not in the answer, nor whoever cannot be read.
    /// </summary>
    /// <param name="personIds">At most <see cref="MaxPeople"/>.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    ValueTask<Result<IReadOnlyList<IdentityPerson>>> ListPeopleAsync(
        IReadOnlyList<Guid> personIds,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Whether an address has an account. That is a secret of its owner: tell it only to whoever proved that the address
    /// is theirs.
    /// </summary>
    /// <param name="email">The address, written in any way.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    ValueTask<Result<bool>> HasAccountAsync(string email, CancellationToken cancellationToken);

    /// <summary>
    /// The language somebody reads at an address, to write to them; <see langword="null"/> when it has no account. It says
    /// whether it has one, so whoever asked for the mail is told nothing of it.
    /// </summary>
    /// <param name="email">The address, written in any way.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    ValueTask<Result<string?>> FindLanguageAsync(string email, CancellationToken cancellationToken);

    /// <summary>
    /// Each time somebody else took the account of a person to an address of theirs and it was given back, the last one
    /// first. What was done in their name in between was not done by them. Whoever took it was in before that moment too,
    /// and nobody knows since when: what was done a little earlier is for a person to look at. The ones that
    /// were given back before the platform kept when they were taken are not told.
    /// </summary>
    /// <param name="personId">Whose account.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    ValueTask<Result<IReadOnlyList<AccountTakeover>>> ListTakeoversAsync(
        Guid personId,
        CancellationToken cancellationToken
    );
}
