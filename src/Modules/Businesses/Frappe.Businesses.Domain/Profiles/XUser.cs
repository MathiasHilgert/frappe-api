using System.Text.RegularExpressions;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>A user of X, without the <c>@</c>. The link is made from it, so nobody writes another one.</summary>
internal sealed partial record XUser : IValueObject<string>
{
    public const int MaxLength = 15;
    public const string InvalidCode = "businesses.x_user.invalid";

    private XUser(string value) => Value = value;

    public string Value { get; }

    public string Link => $"https://x.com/{Value}";

    public static Result<XUser> Create(string? value)
    {
        var user = SocialUser.Read(value);
        return Shape().IsMatch(user)
            ? new XUser(user)
            : Error.Validation(InvalidCode, "It is not a user of X, such as laesquina.");
    }

    public static XUser FromStorage(string value) => new(value);

    [GeneratedRegex(
        @"^[A-Za-z0-9_]{1,15}\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex Shape();
}
