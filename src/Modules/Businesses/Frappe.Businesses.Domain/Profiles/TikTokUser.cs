using System.Text.RegularExpressions;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>A user of TikTok, without the <c>@</c>. The link is made from it, so nobody writes another one.</summary>
internal sealed partial record TikTokUser : IValueObject<string>
{
    public const int MaxLength = 24;
    public const string InvalidCode = "businesses.tiktok_user.invalid";

    private TikTokUser(string value) => Value = value;

    public string Value { get; }

    public string Link => $"https://tiktok.com/@{Value}";

    public static Result<TikTokUser> Create(string? value)
    {
        var user = SocialUser.Read(value);
        return Shape().IsMatch(user)
            ? new TikTokUser(user)
            : Error.Validation(InvalidCode, "It is not a user of TikTok, such as laesquina.");
    }

    public static TikTokUser FromStorage(string value) => new(value);

    [GeneratedRegex(
        @"^(?!\.+\z)[A-Za-z0-9._]{1,24}\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex Shape();
}
