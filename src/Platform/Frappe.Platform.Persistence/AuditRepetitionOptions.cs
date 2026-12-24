using System.ComponentModel.DataAnnotations;

namespace Frappe.Platform.Persistence;

/// <summary>
/// How many times the audit writes the same refusal, or the same failure to come in, before it only counts them. A change
/// is always written.
/// </summary>
public sealed class AuditRepetitionOptions
{
    public const string Section = "Audit:Repetitions";

    /// <summary>How many of the same are written whole in a window.</summary>
    [Range(1, 1000)]
    public int First { get; set; } = 5;

    /// <summary>How long a window is. One entry at its end says how many more there were.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(10);
}
