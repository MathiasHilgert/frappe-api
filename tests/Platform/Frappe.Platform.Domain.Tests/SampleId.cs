namespace Frappe.Platform.Domain.Tests;

internal readonly record struct SampleId(Guid Value) : IValueObject<Guid>
{
    public static SampleId New() => new(Guid.CreateVersion7());
}
