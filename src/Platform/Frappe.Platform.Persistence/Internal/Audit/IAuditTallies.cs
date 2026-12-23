namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>What is waiting to be told. It is in PostgreSQL, so that a count Valkey loses is known to be lost.</summary>
internal interface IAuditTallies
{
    /// <summary>Whether it is written down.</summary>
    Task<bool> IsOpenAsync(string id, CancellationToken cancellationToken);

    /// <summary>Writes down that there is one. One that is there already stays as it was.</summary>
    Task OpenAsync(AuditTally tally, CancellationToken cancellationToken);

    /// <summary>The ones that are due, the oldest first.</summary>
    /// <param name="now">The moment.</param>
    /// <param name="after">The one to go on from; none to start with the oldest.</param>
    /// <param name="limit">How many at most.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    Task<IReadOnlyList<AuditTally>> ListDueAsync(
        DateTimeOffset now,
        AuditTally? after,
        int limit,
        CancellationToken cancellationToken
    );

    /// <summary>Changes what one will tell. One that was told meanwhile stays gone.</summary>
    Task RewriteAsync(AuditTally tally, string note, CancellationToken cancellationToken);

    /// <summary>Gives one up, without telling it.</summary>
    Task DropAsync(string id, CancellationToken cancellationToken);
}
