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

    /// <summary>How many times a trigger is run when the database fails transiently, the first run included.</summary>
    [Range(1, 20)]
    public int MaxAttempts { get; set; } = 4;

    /// <summary>The delay before the first retry; each later retry doubles it.</summary>
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromMilliseconds(100);
}
