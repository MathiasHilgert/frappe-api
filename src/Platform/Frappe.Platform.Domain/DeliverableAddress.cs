using System.Globalization;
using System.Text;

namespace Frappe.Platform.Domain;

/// <summary>An address of mail as those who carry it read it: in ASCII, and nothing else gets there for sure.</summary>
public static class DeliverableAddress
{
    /// <summary>
    /// Only what the name of a host may have: a wide comma or <c>@</c> would end as a real one, and the mail at somebody else.
    /// </summary>
    private static readonly IdnMapping Domains = new() { UseStd3AsciiRules = true };

    /// <summary>
    /// <c>ana@peña.com</c> is <c>ana@xn--pea-8ma.com</c>: a domain has a way to be written in ASCII, and what is before the
    /// <c>@</c> has none. Nothing when no mail would get there.
    /// </summary>
    /// <param name="address">An address alone, as a person writes it.</param>
    public static string? Of(string address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return WithDomain(address, Domains.GetAscii);
    }

    /// <summary>
    /// The address as a person reads it, the same one whichever way its domain was written: <c>ana@xn--pea-8ma.com</c> is
    /// <c>ana@peña.com</c>. What tells one person from another is this one. Nothing when no mail would get there.
    /// </summary>
    /// <param name="address">An address alone, as a person writes it.</param>
    public static string? Readable(string address)
    {
        ArgumentNullException.ThrowIfNull(address);
        // A letter nobody sees is left out of a domain without a word: it is looked for before.
        return WrittenText.IsAddress(address)
            ? WithDomain(address, domain => Domains.GetUnicode(Domains.GetAscii(domain)))
            : null;
    }

    private static string? WithDomain(string address, Func<string, string> write)
    {
        var at = address.LastIndexOf('@', StringComparison.Ordinal);
        if (address.Length > ContactText.MaxEmailLength || at < 0 || !Ascii.IsValid(address.AsSpan(0, at)))
            return null;

        try
        {
            return $"{address[..at]}@{write(address[(at + 1)..])}";
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
