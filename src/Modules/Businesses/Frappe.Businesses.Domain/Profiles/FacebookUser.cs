using System.Text.RegularExpressions;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>A page or a user of Facebook, without the <c>@</c>. The link is made from it, so nobody writes another one.</summary>
internal sealed partial record FacebookUser : IValueObject<string>
{
    public const int MaxLength = 75;
    public const string InvalidCode = "businesses.facebook_user.invalid";

    private FacebookUser(string value) => Value = value;

    public string Value { get; }

    public string Link => $"https://facebook.com/{Value}";

    public static Result<FacebookUser> Create(string? value)
    {
        var user = SocialUser.Read(value);
        return Shape().IsMatch(user)
            ? new FacebookUser(user)
            : Error.Validation(InvalidCode, "It is not a user of Facebook, such as laesquina.");
    }

    public static FacebookUser FromStorage(string value) => new(value);

    [GeneratedRegex(
        @"^(?!\.+\z)[A-Za-z0-9.\-]{1,75}\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex Shape();
}
