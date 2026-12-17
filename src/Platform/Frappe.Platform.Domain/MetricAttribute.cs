using System.Diagnostics.CodeAnalysis;

namespace Frappe.Platform.Domain;

/// <summary>
/// Declares a business fact on a domain event. The platform adds the <c>frappe.</c> prefix and increments the
/// counter only after a successful commit.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class MetricAttribute(string name) : Attribute
{
    /// <summary>The hand-written metric name, <c>module.entity.metric</c>.</summary>
    public string Name { get; } = name;

    /// <summary>Names of the event properties used as labels. Only bounded values are allowed.</summary>
    [SuppressMessage(
        "Performance",
        "CA1819:Properties should not return arrays",
        Justification = "Attribute arguments can only be arrays."
    )]
    public string[] Labels { get; set; } = [];
}
