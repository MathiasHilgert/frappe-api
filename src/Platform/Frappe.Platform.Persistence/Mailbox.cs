using System.Globalization;

namespace Frappe.Platform.Persistence;

/// <summary>
/// Where the mail of an address ends up, for a limit that counts what each mailbox gets: whoever writes one address in many
/// ways would otherwise have as many limits.
/// </summary>
public static class Mailbox
{
    private const string Gmail = "gmail.com";

    private static readonly IdnMapping Domains = new();

    /// <summary>
    /// <c>ana+shop@example.com</c> and <c>ana@example.com</c> are one, and so are <c>a.na@gmail.com</c> and
    /// <c>ana@googlemail.com</c>: Gmail does not look at the dots. A domain is the one it is looked up as, whatever letters it
    /// was written with. It is to count and never to write to.
    /// </summary>
    /// <param name="address">An address in lower case.</param>
    public static string Of(string address)
    {
        ArgumentNullException.ThrowIfNull(address);
        var at = address.LastIndexOf('@', StringComparison.Ordinal);
        if (at < 0)
            return address;

        var (person, host) = (address[..at], HostOf(address[(at + 1)..]));
        var tag = person.IndexOf('+', StringComparison.Ordinal);
        if (tag > 0)
            person = person[..tag];

        return host is Gmail or "googlemail.com"
            ? $"{person.Replace(".", string.Empty, StringComparison.Ordinal)}@{Gmail}"
            : $"{person}@{host}";
    }

    private static string HostOf(string written)
    {
        try
        {
            return Domains.GetAscii(written);
        }
        catch (ArgumentException)
        {
            // It is no domain, so no mail gets there: it counts as it is.
            return written;
        }
    }
}
