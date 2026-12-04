using Frappe.Sample.Contracts;

namespace Frappe.Sample.Infrastructure;

/// <summary>Greets: an internal type of the module, registered by its <c>AddSample</c>.</summary>
internal sealed class Greeter
{
    private readonly SampleGreeting _greeting = new("Hello from the sample module.");

    /// <summary>The greeting the module answers with.</summary>
    public SampleGreeting Greet() => _greeting;
}
