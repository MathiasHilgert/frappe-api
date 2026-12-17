using System.ComponentModel.DataAnnotations;

namespace Frappe.Hosting.Defaults;

/// <summary>How many requests one caller may make in one window. Limits are per replica.</summary>
public sealed class RateLimitOptions
{
    [Range(1, 1_000_000)]
    public int PermitLimit { get; set; }

    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(1);
}
