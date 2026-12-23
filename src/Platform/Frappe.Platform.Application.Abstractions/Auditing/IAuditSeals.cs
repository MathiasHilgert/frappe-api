using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>
/// Seals the audit, and tells whether it is still what was sealed. It works as the auditor and holds the signing key, so only
/// in the Jobs host. The seals are where the application has no right at all.
/// </summary>
public interface IAuditSeals
{
    /// <summary>The public half of the key they are signed with, as PEM.</summary>
    string PublicKey { get; }

    /// <summary>
    /// Seals everything committed since the last one, also when there is nothing. What belongs to a transaction that may
    /// still write is left for the next one: it goes by the transactions and never by the clock. It commits by itself.
    /// </summary>
    /// <param name="keptSince">What is before this has been kept for long enough. It is signed with the rest.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    /// <returns>
    /// The seal, or <c>platform.audit.chain_went_back</c> when the database is one restored from a dump, whose transactions
    /// count again from the start.
    /// </returns>
    Task<Result<AuditSeal>> SealAsync(
        IReadOnlyDictionary<AuditBranch, DateTimeOffset> keptSince,
        CancellationToken cancellationToken
    );

    /// <summary>Whether there is a reason to start again: the database is another one, or it is behind its copies.</summary>
    /// <param name="after">The number of the last seal there is a copy of.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    Task<Result> CanStartAgainAsync(long after, CancellationToken cancellationToken);

    /// <summary>
    /// Starts to count again, in a database whose transactions did or that is behind its copies: one seal over all there is.
    /// </summary>
    /// <param name="after">The number of the last seal there is a copy of.</param>
    /// <param name="broken">How many of the seals of before do not hold. It is signed, so nobody starts again to hide it.</param>
    /// <param name="keptSince">What is before this has been kept for long enough.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    /// <returns>The seal, or why it cannot be: nothing went back, or somebody is still writing.</returns>
    Task<Result<AuditSeal>> StartAgainAsync(
        long after,
        int broken,
        IReadOnlyDictionary<AuditBranch, DateTimeOffset> keptSince,
        CancellationToken cancellationToken
    );

    /// <summary>Whether it was made here: it is signed with this key, and it says its own number.</summary>
    bool IsSigned(AuditSeal seal);

    /// <summary>Signs that somebody is erased, so what is missing of them is explained by nothing else.</summary>
    /// <param name="erasure">Which erasure.</param>
    /// <param name="actor">Of whom.</param>
    string SignErasure(Guid erasure, ActorReference actor);

    /// <summary>Whether an erasure was signed here, and is of this actor.</summary>
    bool IsErasureSigned(Guid erasure, ActorReference actor, string signature);

    /// <summary>The seals from one on, in order.</summary>
    Task<IReadOnlyList<AuditSeal>> ListAsync(long from, int take, CancellationToken cancellationToken);

    /// <summary>The number of the last one; zero when there is none.</summary>
    Task<long> LastAsync(CancellationToken cancellationToken);

    /// <summary>Reads again what a seal covers, and tells whatever is not as it says.</summary>
    /// <param name="run">Its number.</param>
    /// <param name="absences">What may be missing.</param>
    /// <param name="newest">The last of the ones the database lost; none when it has them all.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    Task<AuditSealCheck> VerifyAsync(
        long run,
        AuditAbsences absences,
        AuditSeal? newest,
        CancellationToken cancellationToken
    );

    /// <summary>Reads again what a seal covers that the database has lost, and somebody has a copy of.</summary>
    /// <param name="seal">The copy.</param>
    /// <param name="absences">What may be missing.</param>
    /// <param name="newest">The last of the ones that were lost.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    Task<AuditSealCheck> VerifyLostAsync(
        AuditSeal seal,
        AuditAbsences absences,
        AuditSeal newest,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Tells what no seal does: entries that none will ever reach, one of before that waits to be sealed as if it were new, and
    /// whether somebody changed what this is let to see.
    /// </summary>
    /// <param name="newest">The last of the seals the database lost; none when it has them all.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    Task<IReadOnlyList<AuditSealProblem>> InspectAsync(AuditSeal? newest, CancellationToken cancellationToken);
}
