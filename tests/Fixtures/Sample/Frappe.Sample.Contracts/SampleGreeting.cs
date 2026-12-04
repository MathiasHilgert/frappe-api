namespace Frappe.Sample.Contracts;

/// <summary>What the sample module answers with: a public type of its Contracts, which other modules may use.</summary>
/// <param name="Text">The greeting.</param>
public sealed record SampleGreeting(string Text);
