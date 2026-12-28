namespace Frappe.Platform.Messaging;

/// <summary>
/// How many messages of a subscriber each host handles at once, when it is less than what every other may
/// (<c>Messaging:Concurrency</c>). It is for work that is heavy or waits for somebody slow: a hundred that arrive together
/// go a few at a time, and whatever else the host does is not held up. The rest waits in the stream.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AtOnceAttribute(int most) : Attribute
{
    public int Most { get; } = most;
}
