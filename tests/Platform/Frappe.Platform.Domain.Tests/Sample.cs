namespace Frappe.Platform.Domain.Tests;

internal sealed class Sample(SampleId id) : AggregateRoot<SampleId>(id)
{
    public string Name { get; private set; } = string.Empty;

    public void Rename(string name)
    {
        Name = name;
        Raise(new SampleRenamed(Id, name));
    }
}
