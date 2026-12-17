namespace Frappe.Platform.Testing.Sagas;

/// <summary>A timeout a saga step requested.</summary>
/// <param name="Message">The timeout message.</param>
/// <param name="After">How long after the step it fires.</param>
public sealed record RequestedTimeout(object Message, TimeSpan After);
