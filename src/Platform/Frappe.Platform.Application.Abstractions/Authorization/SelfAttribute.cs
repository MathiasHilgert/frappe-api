namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// Anybody who signed in, on what is their own. The message names nobody: its handler takes the person from
/// <see cref="ICurrentPrincipal"/>. One that names a thing, such as a session to close, looks for it by its id and
/// the person's together, so somebody else's is not found.
/// A session whose subject is no UUID has no account, and is refused as no session is.
/// </summary>
public sealed class SelfAttribute : PolicyAttribute;
