namespace Frappe.Platform.Messaging;

/// <summary>
/// How long an inbox remembers what was handled. A message is kept by its stream, and then as a dead letter, for less
/// than this: replayed once it is forgotten, it would have a second effect.
/// </summary>
public static class InboxMemory
{
    public static readonly TimeSpan Length = TimeSpan.FromDays(36);
}
