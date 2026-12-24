namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>That something was repeated in a window, and is told when the window is over.</summary>
/// <param name="Id">Which one: a keyed hash of what makes two of them the same, and of the window.</param>
/// <param name="Kind">The kind of its entry.</param>
/// <param name="Note">The entry, encrypted: it holds who and from where.</param>
/// <param name="DueAt">From when it is told.</param>
internal sealed record AuditTally(string Id, string Kind, string Note, DateTimeOffset DueAt);
