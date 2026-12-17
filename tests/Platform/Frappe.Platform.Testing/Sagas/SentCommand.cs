namespace Frappe.Platform.Testing.Sagas;

/// <summary>A command a saga step sent.</summary>
/// <param name="Message">The command.</param>
/// <param name="ExpiresIn">Its deadline, if it has one.</param>
public sealed record SentCommand(object Message, TimeSpan? ExpiresIn);
