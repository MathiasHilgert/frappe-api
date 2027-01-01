using System.Globalization;
using System.Text;

namespace Frappe.Platform.Domain;

/// <summary>
/// An address of mail in its two forms: the one of those who carry it, in ASCII, since nothing else gets there for sure, and
/// the one of whoever reads it.
/// </summary>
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
        var at = address.LastIndexOf('@', StringComparison.Ordinal);
        if (address.Length > ContactText.MaxEmailLength || at < 0 || !Ascii.IsValid(address.AsSpan(0, at)))
            return null;

        try
        {
            var written = $"{address[..at]}@{Domains.GetAscii(address[(at + 1)..])}";
            return written.Length <= ContactText.MaxEmailLength ? written : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// The address as a person reads it, the same one whichever way its domain was written: <c>ana@xn--pea-8ma.com</c> is
    /// <c>ana@peña.com</c>. What tells one person from another is this one. Nothing when no mail would get there.
    /// </summary>
    /// <param name="address">An address in lower case. Whoever asks still looks at whether it has the shape of one.</param>
    public static string? Readable(string address) =>
        // A letter nobody sees is left out of a domain without a word: it is looked for before.
        Of(address) is { } written
        && WrittenText.IsAddress(address)
            ? ReadableOrAsItIs(written)
            : null;

    /// <summary>
    /// Mail gets to some domains that have no letters to be read with, such as <c>ab--cd.com</c>, or that need one nobody
    /// sees: those stay in ASCII, whichever way they came.
    /// </summary>
    private static string ReadableOrAsItIs(string written)
    {
        var domain = written.LastIndexOf('@', StringComparison.Ordinal) + 1;
        try
        {
            var readable = $"{written[..domain]}{Domains.GetUnicode(written[domain..])}";
            return WrittenText.IsAddress(readable) ? readable : written;
        }
        catch (ArgumentException)
        {
            return written;
        }
    }
}
