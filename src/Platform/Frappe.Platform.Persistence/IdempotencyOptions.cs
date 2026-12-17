using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Persistence;

/// <summary>How long an idempotency key is held and remembered.</summary>
public sealed class IdempotencyOptions
{
    public const string Section = "Idempotency";

    /// <summary>
    /// How long a run holds its key. A host that dies mid-request leaves the key held; once the lease expires,
    /// a retry may take it.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:01", "00:10:00")]
    public TimeSpan Lease { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long a completed key replays its response before it can be used again.</summary>
    [Range(typeof(TimeSpan), "00:01:00", "30.00:00:00")]
    public TimeSpan TimeToLive { get; set; } = TimeSpan.FromHours(24);
}
