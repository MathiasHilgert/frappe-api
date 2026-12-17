namespace Frappe.Platform.Testing;

/// <summary>One measurement of an instrument, with its labels as text.</summary>
public sealed record MetricMeasurement(double Value, IReadOnlyDictionary<string, string> Labels);
