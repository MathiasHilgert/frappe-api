namespace Frappe.Platform.Application.Abstractions;

/// <summary>Declares the service level objectives of a critical operation, next to its policy.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class SloAttribute : Attribute
{
    /// <summary>The availability objective, as a percentage (for example 99.9).</summary>
    public double Availability { get; set; }

    /// <summary>The 95th percentile latency objective, in milliseconds.</summary>
    public int LatencyP95Ms { get; set; }
}
