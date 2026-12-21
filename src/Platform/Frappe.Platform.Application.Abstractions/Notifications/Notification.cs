namespace Frappe.Platform.Application.Abstractions.Notifications;

/// <summary>What a person is told, whatever carries it. It is personal data: it is sent and never stored or logged.</summary>
/// <param name="To">Who is told; the kind of recipient chooses the channel.</param>
/// <param name="Subject">One line that says what it is about.</param>
/// <param name="Text">The whole message, in plain text. It says everything the design says.</param>
public sealed record Notification(Recipient To, string Subject, string Text)
{
    /// <summary>The same message with its design, for a channel that shows one; none sends the text alone.</summary>
    public Html? Html { get; init; }

    /// <summary>The images the design shows.</summary>
    public IReadOnlyList<InlineImage> Images { get; init; } = [];

    // The generated one would put the address and the text in a log.
    public override string ToString() => nameof(Notification);
}
