namespace Frappe.Platform.Testing;

/// <summary>An email as it reached the inbox.</summary>
public sealed record DeliveredEmail(string From, string Subject, string Text)
{
    /// <summary>The design, as it was delivered; empty for a mail that is only text.</summary>
    public string Html { get; init; } = string.Empty;

    /// <summary>The ids of the images that came with it.</summary>
    public IReadOnlyList<string> Images { get; init; } = [];

    public bool Equals(DeliveredEmail? other) =>
        other is not null && (From, Subject, Text) == (other.From, other.Subject, other.Text);

    public override int GetHashCode() => HashCode.Combine(From, Subject, Text);
}
