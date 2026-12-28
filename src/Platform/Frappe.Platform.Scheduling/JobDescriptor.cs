using Frappe.Platform.Triggers;

namespace Frappe.Platform.Scheduling;

/// <summary>A job and what its attributes declare.</summary>
public sealed record JobDescriptor
{
    /// <summary>Its stable name, as <c>&lt;module&gt;.&lt;job&gt;</c>.</summary>
    public required string Name { get; init; }

    public required Type Type { get; init; }

    /// <summary>The module it belongs to; <see langword="null"/> for a job of the platform.</summary>
    public required string? Module { get; init; }

    /// <summary>Its schedule, in UTC.</summary>
    public required string Cron { get; init; }

    public required bool IsPerTenant { get; init; }

    /// <summary>Whether it visits the tenants that do not work too.</summary>
    public bool IncludesClosed { get; init; }

    /// <summary>How the trigger pipeline sees one run.</summary>
    public required TriggerDescriptor Trigger { get; init; }
}
