using System.Net.Mail;
using System.Text.RegularExpressions;

namespace Frappe.Platform.Domain;

/// <summary>
/// What people write when somebody asks how to reach a place: read once, the same in every module. Each method answers
/// it as it is kept, or nothing when it is not one. The type that holds it, and what is told to whoever wrote it, are
/// of the module.
/// </summary>
public static partial class ContactText
{
    /// <summary>What may be written of a telephone, with its separators. A number has 15 digits at most.</summary>
    public const int MaxPhoneLength = 40;
    public const int MaxEmailLength = 254;
    public const int MaxWebsiteLength = 200;
    public const int MaxInstagramLength = 30;
    public const int MaxFacebookLength = 75;
    public const int MaxTikTokLength = 24;
    public const int MaxXLength = 15;

    /// <summary>
    /// A telephone with the code of its country, as <c>+5491155550000</c>. The spaces, dots, dashes and brackets people
    /// write in one are left out.
    /// </summary>
    /// <param name="written">What was written.</param>
    public static string? Phone(string? written)
    {
        var digits = written is { Length: <= MaxPhoneLength }
            ? Separators().Replace(written, string.Empty)
            : string.Empty;
        return International().IsMatch(digits) ? digits : null;
    }

    /// <summary>An address of mail alone, without the name of whoever has it.</summary>
    /// <param name="written">What was written.</param>
    public static string? Email(string? written)
    {
        var address = written?.Trim() ?? string.Empty;
        // The framework also reads "Ana <ana@example.com>" and quoted names, which are not an address alone.
        var isAlone =
            address.Length <= MaxEmailLength
            && WrittenText.IsAddress(address)
            && !address.Any(character => character is '"' or '<' or '(' or '[')
            && MailAddress.TryCreate(address, out var read)
            && string.Equals(read.Address, address, StringComparison.Ordinal)
            && HasADot(read.Host);
        return isAlone ? address : null;
    }

    /// <summary>
    /// The address of a site, as the public opens it. Whoever writes <c>laesquina.com</c> means
    /// <c>https://laesquina.com</c>.
    /// </summary>
    /// <param name="written">What was written.</param>
    public static string? Website(string? written)
    {
        var text = written?.Trim() ?? string.Empty;
        var address = text.Contains("://", StringComparison.Ordinal) ? text : $"https://{text}";
        return address.Length <= MaxWebsiteLength && IsOfASite(address) ? address : null;
    }

    /// <summary>A user of Instagram, without the <c>@</c>.</summary>
    /// <param name="written">What was written.</param>
    public static string? Instagram(string? written) => UserOf(written, InstagramShape());

    /// <summary>A page or a user of Facebook, without the <c>@</c>.</summary>
    /// <param name="written">What was written.</param>
    public static string? Facebook(string? written) => UserOf(written, FacebookShape());

    /// <summary>A user of TikTok, without the <c>@</c>.</summary>
    /// <param name="written">What was written.</param>
    public static string? TikTok(string? written) => UserOf(written, TikTokShape());

    /// <summary>A user of X, without the <c>@</c>.</summary>
    /// <param name="written">What was written.</param>
    public static string? X(string? written) => UserOf(written, XShape());

    /// <summary>
    /// The name alone: many write it with the <c>@</c> before it. One of dots alone is nobody's, and its link would go
    /// to the front page of the network.
    /// </summary>
    private static string? UserOf(string? written, Regex shape)
    {
        var text = written?.Trim() ?? string.Empty;
        var user = text.StartsWith('@', StringComparison.Ordinal) ? text[1..] : text;
        return shape.IsMatch(user) ? user : null;
    }

    /// <summary>
    /// A name with a dot, over the web. What is written before an <c>@</c> looks like the site and is not where it
    /// goes, what nobody sees hides where that is, and no address has quotes or angles: they end the link of a page.
    /// </summary>
    private static bool IsOfASite(string address) =>
        WrittenText.IsAddress(address)
        && !address.AsSpan().ContainsAny("\\\"<>")
        && Uri.TryCreate(address, UriKind.Absolute, out var uri)
        && uri.Scheme is "https" or "http"
        && uri.UserInfo.Length == 0
        && uri.HostNameType == UriHostNameType.Dns
        && NameOf(uri) is { } host
        && HasADot(host);

    /// <summary>
    /// The name of the site as it is asked for, or nothing when it is none: the framework takes some that it cannot
    /// write.
    /// </summary>
    private static string? NameOf(Uri uri)
    {
        try
        {
            return uri.IdnHost;
        }
        catch (UriFormatException)
        {
            return null;
        }
    }

    private static bool HasADot(string host) =>
        host.Split('.') is { Length: > 1 } labels && labels.All(label => label.Length > 0);

    [GeneratedRegex(@"[\s().\-]", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Separators();

    [GeneratedRegex(
        @"^\+[1-9][0-9]{6,14}\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex International();

    [GeneratedRegex(
        @"^(?!\.+\z)[A-Za-z0-9._]{1,30}\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex InstagramShape();

    [GeneratedRegex(
        @"^(?!\.+\z)[A-Za-z0-9.\-]{1,75}\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex FacebookShape();

    [GeneratedRegex(
        @"^(?!\.+\z)[A-Za-z0-9._]{1,24}\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex TikTokShape();

    [GeneratedRegex(
        @"^[A-Za-z0-9_]{1,15}\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex XShape();
}
