namespace Frappe.Platform.Testing;

/// <summary>An entry of a module's dead-letter stream.</summary>
/// <param name="Headers">The original message's headers plus the dead-letter ones.</param>
/// <param name="Payload">The original payload.</param>
public sealed record DeadLetter(IReadOnlyDictionary<string, string> Headers, string Payload);
