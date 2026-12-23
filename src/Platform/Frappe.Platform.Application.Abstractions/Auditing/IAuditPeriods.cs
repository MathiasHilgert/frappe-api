namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>
/// The periods the audit is kept in. Ending one takes the whole audit for a moment, and it is given only when nobody is
/// using it: whoever asks may be told to come back. It works as the auditor, so only in the Jobs host, and each call commits
/// by itself.
/// </summary>
public interface IAuditPeriods
{
    /// <summary>Makes room from now until so many months ahead.</summary>
    /// <returns>Whether it is all there; not when the audit was in use without a pause.</returns>
    Task<bool> PrepareAsync(int months, CancellationToken cancellationToken);

    /// <summary>Every period there is, the oldest first. What fitted in none is in no period.</summary>
    Task<IReadOnlyList<AuditPeriod>> ListAsync(CancellationToken cancellationToken);

    /// <summary>What a branch takes on disk, with its indexes, what its entries touched and what fitted in no period.</summary>
    Task<long> SizeAsync(AuditBranch branch, CancellationToken cancellationToken);

    /// <summary>When the oldest of a branch was, or <see langword="null"/> when it holds nothing.</summary>
    Task<DateTimeOffset?> OldestAsync(AuditBranch branch, CancellationToken cancellationToken);

    /// <summary>How many a period holds: entries, or addresses and devices of them.</summary>
    Task<long> CountAsync(AuditBranch branch, DateOnly starts, CancellationToken cancellationToken);

    /// <summary>Ends a period with all it holds. Nothing younger than thirty days is, whoever asks.</summary>
    /// <returns>Whether it is gone, now or before; not when the audit was in use without a pause.</returns>
    Task<bool> DropAsync(AuditBranch branch, DateOnly starts, CancellationToken cancellationToken);

    /// <summary>
    /// Ends what fitted in no period and is older than <paramref name="before"/>, and than thirty days whatever it is.
    /// </summary>
    /// <returns>How many there were: none, unless somebody let the room run out.</returns>
    Task<long> DropSpareAsync(AuditBranch branch, DateTimeOffset before, CancellationToken cancellationToken);
}
