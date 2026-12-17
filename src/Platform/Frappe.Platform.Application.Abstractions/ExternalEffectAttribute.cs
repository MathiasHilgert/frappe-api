namespace Frappe.Platform.Application.Abstractions;

/// <summary>
/// Marks a handler that performs an external side effect. The platform runs it with no ambient unit of work.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ExternalEffectAttribute : Attribute
{
    /// <summary>
    /// How long the provider remembers an idempotency key. A message older than that is dead-lettered and never
    /// executed: the provider would no longer recognise a repeated call.
    /// </summary>
    public int KeyRetentionHours { get; init; } = 24;
}
