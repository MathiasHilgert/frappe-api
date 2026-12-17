namespace Frappe.Samples;

public sealed class SampleTests
{
    [Test]
    [Quarantine(12)]
    public Task Flaky() => Task.CompletedTask;
}
