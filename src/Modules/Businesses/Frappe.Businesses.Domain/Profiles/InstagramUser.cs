using System.Text.RegularExpressions;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>A user of Instagram, without the <c>@</c>. The link is made from it, so nobody writes another one.</summary>
internal sealed partial record InstagramUser : IValueObject<string>
{
    public const int MaxLength = 30;
    public const string InvalidCode = "businesses.instagram_user.invalid";

    private InstagramUser(string value) => Value = value;

    public string Value { get; }

    public string Link => $"https://instagram.com/{Value}";

    public static Result<InstagramUser> Create(string? value)
    {
        var user = SocialUser.Read(value);
        return Shape().IsMatch(user)
            ? new InstagramUser(user)
            : Error.Validation(InvalidCode, "It is not a user of Instagram, such as laesquina.");
    }

    public static InstagramUser FromStorage(string value) => new(value);

    [GeneratedRegex(
        @"^(?!\.+\z)[A-Za-z0-9._]{1,30}\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex Shape();
}
