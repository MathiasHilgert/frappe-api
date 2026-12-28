namespace Frappe.Platform.Persistence;

/// <summary>
/// Where the mail of an address ends up, for a limit that counts what each mailbox gets: whoever writes one address in many
/// ways would otherwise have as many limits.
/// </summary>
public static class Mailbox
{
    private const string Gmail = "gmail.com";

    /// <summary>
    /// <c>ana+shop@example.com</c> and <c>ana@example.com</c> are one, and so are <c>a.na@gmail.com</c> and
    /// <c>ana@googlemail.com</c>: Gmail does not look at the dots. It is to count and never to write to.
    /// </summary>
    /// <param name="address">An address in lower case.</param>
    public static string Of(string address)
    {
        ArgumentNullException.ThrowIfNull(address);
        var at = address.LastIndexOf('@', StringComparison.Ordinal);
        if (at < 0)
            return address;

        var (person, host) = (address[..at], address[(at + 1)..]);
        var tag = person.IndexOf('+', StringComparison.Ordinal);
        if (tag > 0)
            person = person[..tag];

        return host is Gmail or "googlemail.com"
            ? $"{person.Replace(".", string.Empty, StringComparison.Ordinal)}@{Gmail}"
            : $"{person}@{host}";
    }
}
