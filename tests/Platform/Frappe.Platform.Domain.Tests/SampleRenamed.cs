namespace Frappe.Platform.Domain.Tests;

internal sealed record SampleRenamed(SampleId SampleId, string Name) : IDomainEvent;
