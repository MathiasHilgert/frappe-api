namespace Frappe.Platform.Triggers;

/// <summary>
/// What a trigger asked of the database took longer than it may, most likely because somebody else holds it. <see cref="ITriggerRetryStrategy"/> throws
/// it, and the run ends with <see cref="PlatformErrors.WaitedTooLong"/>.
/// </summary>
public sealed class WaitedTooLongException : Exception
{
    private const string Text = "The database took too long, most likely because somebody else holds what this needs.";

    public WaitedTooLongException()
        : base(Text) { }

    public WaitedTooLongException(string message)
        : base(message) { }

    public WaitedTooLongException(string message, Exception innerException)
        : base(message, innerException) { }

    public WaitedTooLongException(Exception innerException)
        : base(Text, innerException) { }
}
