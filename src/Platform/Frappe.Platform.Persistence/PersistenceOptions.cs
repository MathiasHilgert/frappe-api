using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Persistence;

/// <summary>How runtime hosts reach PostgreSQL.</summary>
public sealed class PersistenceOptions
{
    public const string Section = "Persistence";

    /// <summary>
    /// The connection string of the runtime role: not the owner of any table and with <c>NOBYPASSRLS</c>,
    /// so row-level security applies to everything a runtime host does.
    /// </summary>
    [Required]
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>
    /// The most connections this host has open. Whoever comes when all are taken waits for one. The database has a number of
    /// them for every host and replica together, 100 unless it is told otherwise, so what all may open has to fit in it:
    /// with no limit, a crowd at one host leaves the others with none. One of these is enough for many requests a second. It is never
    /// fewer than what the jobs that may run at once hold together, or they could wait for each other.
    /// </summary>
    [Range(17, 1_000)]
    public int MaxConnections { get; set; } = 20;

    /// <summary>How many times a trigger is run when the database fails transiently, the first run included.</summary>
    [Range(1, 20)]
    public int MaxAttempts { get; set; } = 4;

    /// <summary>The delay before the first retry; each later retry doubles it.</summary>
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// How long a statement of a unit of work that writes may take, all that it waits for somebody else included. Past it,
    /// whoever asked is told to come back, and it is not run again: it waited already. It is longer than a migration waits
    /// for a table (<c>Migrator:LockTimeout</c>), which would refuse the requests of that moment, and shorter than the 30
    /// seconds in which the connection gives up on all the statements it sent at once, whose caller is told the same.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:01", "00:00:28")]
    public TimeSpan StatementTimeout { get; set; } = TimeSpan.FromSeconds(25);
}
