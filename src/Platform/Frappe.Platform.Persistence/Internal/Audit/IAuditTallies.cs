namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>What is waiting to be told. It is in PostgreSQL, so that a count Valkey loses is known to be lost.</summary>
internal interface IAuditTallies
{
    /// <summary>Whether it is written down.</summary>
    Task<bool> IsOpenAsync(string id, CancellationToken cancellationToken);

    /// <summary>Writes down that there is one. One that is there already stays as it was.</summary>
    Task OpenAsync(AuditTally tally, CancellationToken cancellationToken);

    /// <summary>The ones that are due, the oldest first.</summary>
    Task<IReadOnlyList<AuditTally>> ListDueAsync(DateTimeOffset now, int limit, CancellationToken cancellationToken);

    /// <summary>Gives one up, without telling it.</summary>
    Task DropAsync(string id, CancellationToken cancellationToken);
}
