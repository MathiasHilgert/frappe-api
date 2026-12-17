namespace Frappe.Platform.Scheduling;

/// <summary>How one tick ended in the Jobs host.</summary>
public enum JobOutcome
{
    /// <summary>A global job succeeded, or a per-tenant one asked for its run in every active tenant.</summary>
    Completed = 0,

    Failed = 1,

    /// <summary>The previous tick is still running.</summary>
    Skipped = 2,
}
