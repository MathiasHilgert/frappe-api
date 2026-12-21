namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// Anybody who signed in, on what is their own. The message names nobody: its handler takes the person from
/// <see cref="ICurrentPrincipal"/>, so a request has no way to ask for somebody else's.
/// </summary>
public sealed class SelfAttribute : PolicyAttribute;
