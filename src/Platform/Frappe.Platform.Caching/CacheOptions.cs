using System.ComponentModel.DataAnnotations;
using Frappe.Platform.Caching.Internal;

namespace Frappe.Platform.Caching;

/// <summary>Where the shared cache is and how far a replica may drift from it.</summary>
public sealed class CacheOptions
{
    public const string Section = "Cache";

    /// <summary>
    /// The address of Valkey in StackExchange.Redis form: <c>valkey:6379,password=...,ssl=true</c>.
    /// </summary>
    [Required]
    [ValkeyConnectionString]
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>
    /// The longest a replica keeps a value in its own memory. An invalidation reaches every replica at once; this
    /// is how stale one can get when it missed the notice.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan MemoryLifetime { get; set; } = TimeSpan.FromMinutes(1);
}
