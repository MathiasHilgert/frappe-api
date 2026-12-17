namespace Frappe.Platform.Triggers;

/// <summary>What the pipeline hands to the trigger body for one attempt.</summary>
/// <param name="Services">The dependency injection scope of this attempt. A retry gets a fresh one.</param>
/// <param name="IsExpired">The result of the deadline check, for the handler's state machine.</param>
/// <param name="Attempt">The attempt number, starting at 1.</param>
public sealed record TriggerScope(IServiceProvider Services, bool IsExpired, int Attempt);
